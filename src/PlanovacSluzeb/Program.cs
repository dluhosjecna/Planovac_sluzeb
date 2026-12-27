// Autor: Michael Dluhoš
// Popis: Vstupní bod aplikace a jednoduché interaktivní konzolové rozhraní.
//        Po spuštění nikdy nezačne počítat samo – vždy čeká na pokyn uživatele.

using System.Text;
using System.Text.Json;

namespace PlanovacSluzeb;

public class Program
{
    private static readonly JsonSerializerOptions JsonVolby = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true
    };

    public static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        string slozkaLogu = Path.Combine(AppContext.BaseDirectory, "logs");
        using var logger = new Logger(slozkaLogu);
        var resic = new ParalelniResic(logger);

        Konfigurace? aktualniKonfig = null;
        string? aktualniCesta = null;
        DateTime posledniZmenaSouboru = DateTime.MinValue;

        // Ošetření Ctrl+C: čistě zastaví všechna vlákna a zapíše ukončení do logu
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            Console.WriteLine("\nZachyceno přerušení (Ctrl+C) – ukončuji vlákna a aplikaci...");
            resic.Zastav();
            logger.Zapis("SYSTEM", "Aplikace ukončena signálem Ctrl+C.");
            Environment.Exit(0);
        };

        // Pokud uživatel předal cestu ke konfiguraci jako argument příkazové řádky, načteme ji (ale nespustíme výpočet!)
        if (args.Length > 0 && File.Exists(args[0]))
        {
            aktualniKonfig = NactiKonfiguraci(args[0], logger);
            if (aktualniKonfig != null)
            {
                aktualniCesta = Path.GetFullPath(args[0]);
                posledniZmenaSouboru = File.GetLastWriteTimeUtc(aktualniCesta);
            }
        }

        Console.WriteLine("==============================================================");
        Console.WriteLine("   PLÁNOVÁNÍ SLUŽEB LÉKAŘŮ V NEMOCNICI (Paralelní řešič C#)");
        Console.WriteLine("==============================================================");
        Console.WriteLine($"Logovací soubor: {logger.CestaKSouboru}");
        Console.WriteLine($"Počet logických jader CPU: {Environment.ProcessorCount}");
        Console.WriteLine("Poznámka: Výpočet se nespouští automaticky. Napiš 'napoveda' pro seznam příkazů.");
        Console.WriteLine();

        VypisNapovedu();

        // Hlavní interaktivní smyčka – běží na hlavním vlákně, takže reaguje i během intenzivního výpočtu
        bool pokracovat = true;
        while (pokracovat)
        {
            Console.Write("\n> ");
            string? vstup = Console.ReadLine();
            if (vstup == null) break;

            string radek = vstup.Trim().TrimStart('\uFEFF');
            if (string.IsNullOrEmpty(radek)) continue;

            string[] casti = radek.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            string prikaz = casti[0].ToLowerInvariant();
            string argument = casti.Length > 1 ? casti[1].Trim() : "";

            switch (prikaz)
            {
                case "nacist":
                case "load":
                    if (resic.Bezi)
                    {
                        Console.WriteLine("Nelze měnit konfiguraci během běžícího výpočtu. Nejdříve výpočet zastav nebo použij 'restart'.");
                        break;
                    }

                    string? cesta = string.IsNullOrEmpty(argument) ? VyberKonfiguraciZeSlozky() : argument.Trim('"');
                    if (string.IsNullOrEmpty(cesta)) break;

                    var novaKonfig = NactiKonfiguraci(cesta, logger);
                    if (novaKonfig != null)
                    {
                        aktualniKonfig = novaKonfig;
                        aktualniCesta = Path.GetFullPath(cesta);
                        posledniZmenaSouboru = File.GetLastWriteTimeUtc(aktualniCesta);
                        VypisSouhrnKonfigurace(aktualniKonfig, aktualniCesta);
                    }
                    break;

                case "nastaveni":
                case "config":
                    if (aktualniKonfig == null)
                    {
                        Console.WriteLine("Nejprve načti konfiguraci příkazem 'nacist'.");
                        break;
                    }
                    if (resic.Bezi)
                    {
                        Console.WriteLine("Konfiguraci lze upravovat před spuštěním výpočtu.");
                        break;
                    }
                    UpravNastaveni(aktualniKonfig, logger);
                    VypisSouhrnKonfigurace(aktualniKonfig, aktualniCesta);
                    break;

                case "start":
                    if (aktualniKonfig == null)
                    {
                        Console.WriteLine("Není načtena žádná konfigurace. Použij nejdříve příkaz 'nacist'.");
                        break;
                    }
                    if (resic.Spust(aktualniKonfig))
                    {
                        if (resic.ProblemySplnitelnosti.Count > 0)
                        {
                            Console.WriteLine("Výpočet odhalil, že přípustný rozpis NEEXISTUJE:");
                            foreach (var p in resic.ProblemySplnitelnosti)
                                Console.WriteLine($"  ! {p}");
                        }
                        else
                        {
                            Console.WriteLine($"Generování spuštěno na {aktualniKonfig.PocetVlaken} vláknech ({resic.CelkemUkolu} úkolů ve frontě).");
                            Console.WriteLine("Použij 'stav' pro sledování průběhu, 'pauza' pro pozastavení, 'vysledky' pro zobrazení rozpisů.");
                        }
                    }
                    break;

                case "stav":
                case "status":
                    VypisStav(resic, aktualniKonfig);
                    break;

                case "pauza":
                case "pause":
                    if (!resic.Bezi)
                        Console.WriteLine("Výpočet právě neběží.");
                    else if (resic.Pozastaveno)
                        Console.WriteLine("Výpočet je už pozastaven.");
                    else
                    {
                        resic.Pauza();
                        Console.WriteLine("Výpočet POZASTAVEN. Pro pokračování napiš 'resume'.");
                    }
                    break;

                case "resume":
                case "pokracovat":
                    if (!resic.Bezi || !resic.Pozastaveno)
                        Console.WriteLine("Výpočet není pozastaven.");
                    else
                    {
                        resic.Resume();
                        Console.WriteLine("Výpočet OBNOVEN.");
                    }
                    break;

                case "restart":
                    if (aktualniKonfig == null)
                    {
                        Console.WriteLine("Není načtena žádná konfigurace.");
                        break;
                    }
                    Console.WriteLine("Restartuji výpočet od začátku...");
                    resic.Zastav();
                    // Pokud uživatel mezitím upravil JSON na disku, znovu ho načteme; jinak ponecháme jeho interaktivní 'nastaveni'
                    if (!string.IsNullOrEmpty(aktualniCesta) && File.Exists(aktualniCesta))
                    {
                        DateTime casSouboru = File.GetLastWriteTimeUtc(aktualniCesta);
                        if (casSouboru != posledniZmenaSouboru)
                        {
                            var obnovena = NactiKonfiguraci(aktualniCesta, logger);
                            if (obnovena != null)
                            {
                                aktualniKonfig = obnovena;
                                posledniZmenaSouboru = casSouboru;
                                Console.WriteLine("Soubor konfigurace se na disku změnil – byla načtena nová verze.");
                            }
                        }
                    }
                    if (resic.Spust(aktualniKonfig))
                    {
                        if (resic.ProblemySplnitelnosti.Count > 0)
                        {
                            Console.WriteLine("Výpočet odhalil, že přípustný rozpis NEEXISTUJE:");
                            foreach (var p in resic.ProblemySplnitelnosti)
                                Console.WriteLine($"  ! {p}");
                        }
                        else
                        {
                            Console.WriteLine($"Nový výpočet spuštěn na {aktualniKonfig.PocetVlaken} vláknech ({resic.CelkemUkolu} úkolů).");
                        }
                    }
                    break;

                case "stop":
                    if (!resic.Bezi)
                        Console.WriteLine("Výpočet neběží.");
                    else
                    {
                        resic.Zastav();
                        Console.WriteLine("Výpočet byl zastaven.");
                    }
                    break;

                case "vysledky":
                case "results":
                    if (aktualniKonfig == null)
                    {
                        Console.WriteLine("Není načtena žádná konfigurace.");
                        break;
                    }
                    int maxZobrazit = 5;
                    if (!string.IsNullOrEmpty(argument) && int.TryParse(argument, out int n) && n > 0)
                        maxZobrazit = n;
                    VypisVysledky(resic, aktualniKonfig, maxZobrazit);
                    break;

                case "vykaz":
                case "hodiny":
                    if (aktualniKonfig == null)
                    {
                        Console.WriteLine("Není načtena žádná konfigurace.");
                        break;
                    }
                    int cisloRozpisu = 1;
                    if (!string.IsNullOrEmpty(argument) && int.TryParse(argument, out int idx) && idx > 0)
                        cisloRozpisu = idx;
                    VypisVykazHodin(resic, aktualniKonfig, cisloRozpisu, logger);
                    break;

                case "napoveda":
                case "help":
                    VypisNapovedu();
                    break;

                case "konec":
                case "exit":
                case "quit":
                    Console.WriteLine("Ukončuji všechna vlákna a aplikaci...");
                    resic.Zastav();
                    logger.Zapis("SYSTEM", "Aplikace řádně ukončena uživatelem.");
                    pokracovat = false;
                    break;

                default:
                    Console.WriteLine($"Neznámý příkaz '{prikaz}'. Napiš 'napoveda' pro seznam příkazů.");
                    break;
            }
        }
    }

    private static void VypisNapovedu()
    {
        Console.WriteLine("Dostupné příkazy:");
        Console.WriteLine("  nacist [soubor]  - Načte konfiguraci nemocnice ze souboru JSON (bez parametru zobrazí seznam)");
        Console.WriteLine("  nastaveni        - Upraví režim (BEZ_OMEZENI / LIMIT / TIMEOUT), limit, timeout a počet vláken");
        Console.WriteLine("  start            - Zahájí paralelní generování rozpisů");
        Console.WriteLine("  stav             - Zobrazí aktuální stav výpočtu a činnost jednotlivých vláken");
        Console.WriteLine("  pauza            - Pozastaví všechna pracovní vlákna (čeká na resume)");
        Console.WriteLine("  resume           - Obnoví pozastavený výpočet");
        Console.WriteLine("  restart          - Ukončí aktuální výpočet, znovu načte konfiguraci a spustí od začátku");
        Console.WriteLine("  stop             - Zastaví probíhající výpočet bez ukončení aplikace");
        Console.WriteLine("  vysledky [N]     - Zobrazí prvních N nalezených rozpisů v tabulce (výchozí 5)");
        Console.WriteLine("  vykaz [cislo]    - Zobrazí a uloží do CSV mzdový výkaz hodin pro účtárnu (výchozí rozpis #1)");
        Console.WriteLine("  napoveda         - Zobrazí tento přehled");
        Console.WriteLine("  konec            - Bezodkladně ukončí všechna vlákna a celou aplikaci");
    }

    private static string? VyberKonfiguraciZeSlozky()
    {
        // Hledáme složku config/ vedle exe souboru nebo v kořenu projektu
        string[] mozneSlozky =
        {
            Path.Combine(Directory.GetCurrentDirectory(), "config"),
            Path.Combine(AppContext.BaseDirectory, "config"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "config"))
        };

        string? slozka = mozneSlozky.FirstOrDefault(Directory.Exists);
        if (slozka == null)
        {
            Console.WriteLine("Složka 'config' nebyla nalezena. Zadej cestu ručně: nacist cesta\\k\\souboru.json");
            return null;
        }

        var soubory = Directory.GetFiles(slozka, "*.json").OrderBy(f => f).ToArray();
        if (soubory.Length == 0)
        {
            Console.WriteLine($"Ve složce '{slozka}' nejsou žádné .json soubory.");
            return null;
        }

        Console.WriteLine($"Nalezené konfigurace ({slozka}):");
        for (int i = 0; i < soubory.Length; i++)
        {
            Console.WriteLine($"  {i + 1}) {Path.GetFileName(soubory[i])}");
        }

        Console.Write("Vyber číslo konfigurace (nebo zadej cestu k souboru): ");
        string? volba = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(volba)) return null;

        if (int.TryParse(volba, out int cislo) && cislo >= 1 && cislo <= soubory.Length)
            return soubory[cislo - 1];

        return volba.Trim('"');
    }

    private static Konfigurace? NactiKonfiguraci(string cesta, Logger logger)
    {
        try
        {
            if (!File.Exists(cesta))
            {
                Console.WriteLine($"Soubor neexistuje: {cesta}");
                return null;
            }

            string json = File.ReadAllText(cesta, Encoding.UTF8);
            var konfig = JsonSerializer.Deserialize<Konfigurace>(json, JsonVolby);
            if (konfig == null)
            {
                Console.WriteLine("Soubor JSON se nepodařilo načíst (prázdný obsah).");
                return null;
            }

            var chyby = KontrolaPravidel.OverKonfiguraci(konfig);
            if (chyby.Count > 0)
            {
                Console.WriteLine("Konfigurace obsahuje chyby:");
                foreach (var ch in chyby)
                    Console.WriteLine($"  - {ch}");
                logger.Zapis("CHYBA", $"Chybná konfigurace v {cesta}: {string.Join("; ", chyby)}");
                return null;
            }

            logger.Zapis("SYSTEM", $"Načtena konfigurace '{konfig.NazevScenare}' ze souboru {cesta}");
            return konfig;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Chyba při čtení souboru JSON: {ex.Message}");
            logger.Zapis("CHYBA", $"Výjimka při načítání {cesta}: {ex.Message}");
            return null;
        }
    }

    private static void VypisSouhrnKonfigurace(Konfigurace k, string? cesta)
    {
        Console.WriteLine();
        Console.WriteLine($"--- Načtená konfigurace: {k.NazevScenare} ---");
        if (!string.IsNullOrEmpty(cesta))
            Console.WriteLine($"Soubor:        {cesta}");
        Console.WriteLine($"Období:        {k.PocetDnu} dnů | Lékařů: {k.Lekari.Count}");
        Console.WriteLine($"Počet vláken:  {k.PocetVlaken}");
        Console.WriteLine($"Režim:         {k.Rezim}" +
                          (k.Rezim == RezimVyhledavani.LIMIT ? $" (N = {k.LimitReseni})" :
                           k.Rezim == RezimVyhledavani.TIMEOUT ? $" (X = {k.TimeoutSekundy} s)" : ""));
        Console.WriteLine($"Směny:         Denní = {k.Pozadavky.PocetLekaruDenni}" +
                          (k.Pozadavky.PocetLekaruDenniVikend.HasValue ? $" (víkend {k.Pozadavky.PocetLekaruDenniVikend})" : "") +
                          $", Noční = {k.Pozadavky.PocetLekaruNocni}" +
                          (k.Pozadavky.PocetLekaruNocniVikend.HasValue ? $" (víkend {k.Pozadavky.PocetLekaruNocniVikend})" : ""));

        var varovani = KontrolaPravidel.OverEtickaVarovani(k);
        if (varovani.Count > 0)
        {
            Console.WriteLine("Etická / BOZP upozornění (výpočet neblokují):");
            foreach (var v in varovani)
                Console.WriteLine($"  [!] {v}");
        }
    }

    private static void UpravNastaveni(Konfigurace k, Logger logger)
    {
        Console.WriteLine("--- Úprava nastavení výpočtu (Enter = ponechat současnou hodnotu) ---");

        Console.Write($"Počet vláken [{k.PocetVlaken}]: ");
        string? sVlakna = Console.ReadLine()?.Trim();
        if (int.TryParse(sVlakna, out int vlakna) && vlakna >= 1)
            k.PocetVlaken = vlakna;

        Console.Write($"Režim (1=BEZ_OMEZENI, 2=LIMIT, 3=TIMEOUT) [{k.Rezim}]: ");
        string? sRezim = Console.ReadLine()?.Trim();
        if (sRezim == "1") k.Rezim = RezimVyhledavani.BEZ_OMEZENI;
        else if (sRezim == "2") k.Rezim = RezimVyhledavani.LIMIT;
        else if (sRezim == "3") k.Rezim = RezimVyhledavani.TIMEOUT;

        if (k.Rezim == RezimVyhledavani.LIMIT)
        {
            Console.Write($"Limit řešení N [{k.LimitReseni}]: ");
            string? sLimit = Console.ReadLine()?.Trim();
            if (int.TryParse(sLimit, out int lim) && lim >= 1)
                k.LimitReseni = lim;
        }
        else if (k.Rezim == RezimVyhledavani.TIMEOUT)
        {
            Console.Write($"Timeout v sekundách X [{k.TimeoutSekundy}]: ");
            string? sTime = Console.ReadLine()?.Trim();
            if (int.TryParse(sTime, out int t) && t >= 1)
                k.TimeoutSekundy = t;
        }

        logger.Zapis("SYSTEM", $"Upraveno nastavení: Vlákna={k.PocetVlaken}, Režim={k.Rezim}, Limit={k.LimitReseni}, Timeout={k.TimeoutSekundy}s");
    }

    private static void VypisStav(ParalelniResic resic, Konfigurace? konfig)
    {
        Console.WriteLine("================ AKTUÁLNÍ STAV VÝPOČTU ================");
        Console.WriteLine($"Scénář:              {konfig?.NazevScenare ?? "(není načten)"}");
        Console.WriteLine($"Stav:                {resic.PosledniStav}");
        Console.WriteLine($"Uplynulý čas:        {resic.UplynulyCas.TotalSeconds:F2} s");
        Console.WriteLine($"Nalezeno rozpisů:    {resic.CelkemNalezeno}");
        Console.WriteLine($"Fronta úkolů:        zbývá {resic.ZbyvaUkoluVeFronte} z {resic.CelkemUkolu}");

        if (!string.IsNullOrEmpty(resic.PosledniSouborVysledku))
            Console.WriteLine($"Soubor výsledků:     {resic.PosledniSouborVysledku}");

        var stavy = resic.ZiskejStavyVlaken();
        if (stavy.Length > 0)
        {
            Console.WriteLine();
            Console.WriteLine($"{"Vlákno",-10} | {"Stav",-14} | {"Úkoly",-8} | {"Prohledáno stavů",-18} | {"Nalezeno",-10}");
            Console.WriteLine(new string('-', 70));
            foreach (var s in stavy)
            {
                Console.WriteLine($"{"Vlákno " + s.IdVlakna,-10} | {s.Stav,-14} | {s.ZpracovaneUkoly,-8} | {s.ProhledaneStavy,-18} | {s.NalezeneRozpisy,-10}");
            }
        }
        Console.WriteLine("=======================================================");
    }

    private static void VypisVysledky(ParalelniResic resic, Konfigurace konfig, int maxZobrazit)
    {
        var ulozena = resic.ZiskejUlozenaReseni();
        long celkem = Math.Max(resic.CelkemNalezeno, ulozena.Count);

        Console.WriteLine($"Celkem nalezeno přípustných rozpisů: {celkem}");
        if (resic.ProblemySplnitelnosti.Count > 0)
        {
            Console.WriteLine("Důvody nesplnitelnosti:");
            foreach (var p in resic.ProblemySplnitelnosti)
                Console.WriteLine($"  ! {p}");
            return;
        }

        if (ulozena.Count == 0)
        {
            Console.WriteLine("Zatím nebyl uložen žádný rozpis.");
            return;
        }

        var pravidla = new KontrolaPravidel(konfig);
        int pocet = Math.Min(maxZobrazit, ulozena.Count);
        for (int i = 0; i < pocet; i++)
        {
            Console.WriteLine(Vystup.NaformatujRozpis(konfig, pravidla, ulozena[i]));
        }

        if (celkem > pocet)
        {
            Console.WriteLine($"... zobrazeno prvních {pocet} z {celkem} nalezených rozpisů.");
        }
        if (!string.IsNullOrEmpty(resic.PosledniSouborVysledku))
        {
            Console.WriteLine($"Kompletní uložený výstup: {resic.PosledniSouborVysledku}");
        }
    }

    private static void VypisVykazHodin(ParalelniResic resic, Konfigurace konfig, int cisloRozpisu, Logger logger)
    {
        var ulozena = resic.ZiskejUlozenaReseni();
        if (ulozena.Count == 0)
        {
            Console.WriteLine("Zatím není k dispozici žádný nalezený rozpis. Nejdříve spusť výpočet příkazem 'start'.");
            return;
        }

        if (cisloRozpisu < 1 || cisloRozpisu > ulozena.Count)
        {
            Console.WriteLine($"Neplatné číslo rozpisu. Zadej číslo od 1 do {ulozena.Count}.");
            return;
        }

        var pravidla = new KontrolaPravidel(konfig);
        var vybraneReseni = ulozena[cisloRozpisu - 1];

        Console.WriteLine();
        Console.WriteLine(VykazHodin.NaformatujVykaz(konfig, pravidla, vybraneReseni));

        string csvCesta = VykazHodin.UlozVykazCsv(konfig, pravidla, vybraneReseni);
        Console.WriteLine($"Výkaz pro Excel uložen do souboru: {csvCesta}");
        logger.Zapis("VYKAZ", $"Vygenerován mzdový výkaz pro rozpis #{vybraneReseni.CisloReseni}: {csvCesta}");
    }
}
