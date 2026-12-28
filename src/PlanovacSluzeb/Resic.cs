// Autor: Michael Dluhoš
// Popis: Paralelní vyhledávač rozpisů služeb využívající více vláken (Thread),
//        sdílenou frontu úkolů (ConcurrentQueue), pauzu (ManualResetEventSlim),
//        zrušení výpočtu (CancellationTokenSource) a atomické čítače (Interlocked).

using System.Collections.Concurrent;
using System.Diagnostics;

namespace PlanovacSluzeb;

/// <summary>
/// Jeden dílčí úkol ve frontě = částečně vyplněný začátek rozpisu (prefix).
/// Každý úkol je unikátní, takže dvě vlákna nikdy nedělají stejnou práci dvakrát.
/// </summary>
internal class Ukol
{
    public int DalsiSlot { get; set; }
    public int[][] CastecnyRozpis { get; set; } = Array.Empty<int[]>();
}

public class ParalelniResic
{
    private readonly Logger _logger;

    // Synchronizační primitiva
    private ConcurrentQueue<Ukol> _frontaUkolu = new();
    private ManualResetEventSlim _pauzaEvent = new(true); // true = běží, false = pozastaveno
    private CancellationTokenSource? _cts;
    private readonly object _zamekVysledku = new();

    // Stav výpočtu
    private Konfigurace? _konfig;
    private KontrolaPravidel? _pravidla;
    private Thread[] _vlakna = Array.Empty<Thread>();
    private Thread? _hlidaciVlakno;
    private StavVlakna[] _stavyVlaken = Array.Empty<StavVlakna>();
    private readonly Stopwatch _stopky = new();

    private long _celkemNalezeno;
    private int _celkemUkolu;

    public bool Bezi { get; private set; }
    public bool Pozastaveno { get; private set; }
    public string PosledniStav { get; private set; } = "Připraveno (výpočet ještě nezačal)";
    public List<NalezenyRozpis> UlozenaReseni { get; } = new();
    public List<string> ProblemySplnitelnosti { get; private set; } = new();
    public string? PosledniSouborVysledku { get; private set; }
    public string? PosledniChyba { get; private set; }

    public long CelkemNalezeno => Interlocked.Read(ref _celkemNalezeno);
    public int ZbyvaUkoluVeFronte => _frontaUkolu.Count;
    public int CelkemUkolu => _celkemUkolu;
    public TimeSpan UplynulyCas => _stopky.Elapsed;

    public ParalelniResic(Logger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Zahájí paralelní vyhledávání rozpisů podle zadané konfigurace.
    /// </summary>
    public bool Spust(Konfigurace konfig)
    {
        PosledniChyba = null;
        if (Bezi)
        {
            PosledniChyba = "Výpočet už běží! Použij tlačítko Pauza, Stop nebo Restart.";
            return false;
        }

        var chyby = KontrolaPravidel.OverKonfiguraci(konfig);
        if (chyby.Count > 0)
        {
            PosledniChyba = "Chyba v konfiguraci:\n- " + string.Join("\n- ", chyby);
            foreach (var ch in chyby)
            {
                _logger.Zapis("CHYBA", $"Chyba konfigurace: {ch}");
            }
            return false;
        }

        _konfig = konfig;
        _pravidla = new KontrolaPravidel(konfig);

        // Reset předchozích výsledků
        lock (_zamekVysledku)
        {
            UlozenaReseni.Clear();
        }
        Interlocked.Exchange(ref _celkemNalezeno, 0);
        PosledniSouborVysledku = null;
        Pozastaveno = false;
        _pauzaEvent.Set();
        _cts = new CancellationTokenSource();
        _stopky.Reset();

        _logger.Zapis("RESIC", $"Start scénáře '{konfig.NazevScenare}' | Režim: {konfig.Rezim} | Vlákna: {konfig.PocetVlaken} | Dny: {konfig.PocetDnu} | Lékaři: {konfig.Lekari.Count}");

        // Rychlá předběžná kontrola zjevné nesplnitelnosti (např. scénář R5X)
        ProblemySplnitelnosti = _pravidla.OverSplnitelnost();
        if (ProblemySplnitelnosti.Count > 0)
        {
            PosledniStav = "Dokončeno – neexistuje žádný přípustný rozpis (odhaleno předběžnou kontrolou)";
            foreach (var p in ProblemySplnitelnosti)
            {
                _logger.Zapis("RESIC", $"Nesplnitelné: {p}");
            }
            _logger.Zapis("RESIC", "Výpočet skončil s 0 řešeními.");
            return true;
        }

        // Rozdělení stromu vyhledávání na nezávislé počáteční úkoly do sdílené fronty
        _frontaUkolu = VytvorPocatecniUkoly(_pravidla, konfig.PocetVlaken);
        _celkemUkolu = _frontaUkolu.Count;
        _logger.Zapis("RESIC", $"Vytvořeno {_celkemUkolu} nezávislých dílčích úkolů ve frontě.");

        if (_celkemUkolu == 0)
        {
            PosledniStav = "Dokončeno – neexistuje žádný přípustný rozpis";
            _logger.Zapis("RESIC", "Fronta úkolů je prázdná (0 platných počátků).");
            return true;
        }

        // Příprava a spuštění pracovních vláken
        int pocetVlaken = konfig.PocetVlaken;
        _vlakna = new Thread[pocetVlaken];
        _stavyVlaken = new StavVlakna[pocetVlaken];

        Bezi = true;
        PosledniStav = "Běží";
        _stopky.Start();

        for (int i = 0; i < pocetVlaken; i++)
        {
            int id = i + 1;
            _stavyVlaken[i] = new StavVlakna { IdVlakna = id, Stav = "Spouští se" };
            int index = i;

            _vlakna[i] = new Thread(() => PracujVlakno(index))
            {
                Name = $"Vlakno-{id}",
                IsBackground = true
            };
            _vlakna[i].Start();
        }

        // Hlídací vlákno počká na dokončení všech pracovníků a uloží výsledky
        _hlidaciVlakno = new Thread(CekejNaDokonceni)
        {
            Name = "Hlidac",
            IsBackground = true
        };
        _hlidaciVlakno.Start();

        return true;
    }

    /// <summary>
    /// Pozastaví všechna pracovní vlákna (bez zátěže CPU díky ManualResetEventSlim).
    /// </summary>
    public void Pauza()
    {
        if (!Bezi || Pozastaveno) return;

        Pozastaveno = true;
        _stopky.Stop();
        _pauzaEvent.Reset(); // Vlákna se zastaví na _pauzaEvent.Wait()
        PosledniStav = "Pozastaveno (čeká na RESUME)";
        _logger.Zapis("RESIC", "Výpočet POZASTAVEN uživatelem.");
    }

    /// <summary>
    /// Obnoví pozastavená pracovní vlákna.
    /// </summary>
    public void Resume()
    {
        if (!Bezi || !Pozastaveno) return;

        Pozastaveno = false;
        _stopky.Start();
        _pauzaEvent.Set(); // Probudí všechna vlákna
        PosledniStav = "Běží";
        _logger.Zapis("RESIC", "Výpočet OBNOVEN (RESUME).");
    }

    /// <summary>
    /// Bezodkladně zastaví všechna pracovní vlákna a počká na jejich čisté ukončení.
    /// </summary>
    public void Zastav()
    {
        if (!Bezi && _cts == null) return;

        _logger.Zapis("RESIC", "Požadavek na zastavení všech vláken.");
        _cts?.Cancel();
        _pauzaEvent.Set(); // Kdyby byla vlákna v pauze, probudíme je, aby mohla skončit

        foreach (var v in _vlakna)
        {
            if (v != null && v.IsAlive)
                v.Join(3000);
        }

        if (_hlidaciVlakno != null && _hlidaciVlakno.IsAlive)
            _hlidaciVlakno.Join(3000);

        _stopky.Stop();
        Bezi = false;
        Pozastaveno = false;
        PosledniStav = "Zastaveno uživatelem";
    }

    /// <summary>
    /// Počká synchronně na dokončení výpočtu (užitečné pro automatické testy).
    /// </summary>
    public void CekejDoKonce()
    {
        if (_hlidaciVlakno != null && _hlidaciVlakno.IsAlive)
            _hlidaciVlakno.Join();
    }

    /// <summary>
    /// Vrátí vláknově bezpečnou kopii dosud uložených rozpisů (bezpečné čtení i během probíhajícího výpočtu).
    /// </summary>
    public List<NalezenyRozpis> ZiskejUlozenaReseni()
    {
        lock (_zamekVysledku)
        {
            return new List<NalezenyRozpis>(UlozenaReseni);
        }
    }

    /// <summary>
    /// Vrátí kopii aktuálních stavů všech vláken pro bezpečné vypsání uživateli.
    /// </summary>
    public StavVlakna[] ZiskejStavyVlaken()
    {
        var kopie = new StavVlakna[_stavyVlaken.Length];
        for (int i = 0; i < _stavyVlaken.Length; i++)
        {
            kopie[i] = new StavVlakna
            {
                IdVlakna = _stavyVlaken[i].IdVlakna,
                Stav = _stavyVlaken[i].Stav,
                ZpracovaneUkoly = Interlocked.Read(ref _stavyVlaken[i].ZpracovaneUkoly),
                ProhledaneStavy = Interlocked.Read(ref _stavyVlaken[i].ProhledaneStavy),
                NalezeneRozpisy = Interlocked.Read(ref _stavyVlaken[i].NalezeneRozpisy)
            };
        }
        return kopie;
    }

    // --- Jádro paralelního výpočtu ---

    /// <summary>
    /// Rozdělí začátek stromu vyhledávání (1 až 3 první směny) na frontu nezávislých úkolů.
    /// </summary>
    private ConcurrentQueue<Ukol> VytvorPocatecniUkoly(KontrolaPravidel pravidla, int pocetVlaken)
    {
        int cilovyPocet = pocetVlaken * 8;
        int maxHloubkaRozdeleni = Math.Min(3, pravidla.CelkemSlotu - 1);

        var aktualniUroven = new List<int[][]>
        {
            new int[pravidla.CelkemSlotu][]
        };

        int slot = 0;
        while (slot < maxHloubkaRozdeleni && aktualniUroven.Count > 0 && aktualniUroven.Count < cilovyPocet)
        {
            var dalsiUroven = new List<int[][]>();

            foreach (var castecny in aktualniUroven)
            {
                // Spočítáme dosavadní počty směn z částečného rozpisu
                SpocitejStatistiky(castecny, slot, pravidla.PocetLekaru, pravidla.PocetTydnu,
                    out var poctySmen, out var poctyTyden, out var poctyDenniTyden, out var poctyNocniTyden);

                var platneTymy = NajdiPlatneTymyProSlot(pravidla, slot, castecny, poctySmen, poctyTyden);
                foreach (var tym in platneTymy)
                {
                    // Dočasně započítáme tým pro ořezání minim
                    int tyden = (slot / 2) / 7;
                    bool jeNocni = (slot % 2 == 1);
                    AktualizujPocty(tym, tyden, jeNocni, +1, poctySmen, poctyTyden, poctyDenniTyden, poctyNocniTyden);

                    if (pravidla.LzeSplnitMinimaPoSlotu(slot, tym, poctySmen, poctyTyden, poctyDenniTyden, poctyNocniTyden))
                    {
                        var kopie = new int[pravidla.CelkemSlotu][];
                        Array.Copy(castecny, kopie, slot);
                        kopie[slot] = tym;
                        dalsiUroven.Add(kopie);
                    }

                    AktualizujPocty(tym, tyden, jeNocni, -1, poctySmen, poctyTyden, poctyDenniTyden, poctyNocniTyden);
                }
            }

            aktualniUroven = dalsiUroven;
            slot++;
        }

        var fronta = new ConcurrentQueue<Ukol>();
        foreach (var rozpis in aktualniUroven)
        {
            fronta.Enqueue(new Ukol { DalsiSlot = slot, CastecnyRozpis = rozpis });
        }
        return fronta;
    }

    /// <summary>
    /// Hlavní smyčka jednoho pracovního vlákna: bere úkoly z fronty a prohledává je.
    /// </summary>
    private void PracujVlakno(int indexVlakna)
    {
        var stav = _stavyVlaken[indexVlakna];
        var pravidla = _pravidla!;
        var token = _cts!.Token;

        stav.Stav = "Pracuje";
        _logger.Zapis($"VLAKNO-{stav.IdVlakna}", "Pracovní vlákno spuštěno.");

        try
        {
            while (!token.IsCancellationRequested && _frontaUkolu.TryDequeue(out var ukol))
            {
                ZkontrolujPauzuATimeout(stav, token);
                if (token.IsCancellationRequested) break;

                SpocitejStatistiky(ukol.CastecnyRozpis, ukol.DalsiSlot, pravidla.PocetLekaru, pravidla.PocetTydnu,
                    out var poctySmen, out var poctyTyden, out var poctyDenniTyden, out var poctyNocniTyden);

                HledejRekurzivne(
                    ukol.DalsiSlot,
                    ukol.CastecnyRozpis,
                    poctySmen,
                    poctyTyden,
                    poctyDenniTyden,
                    poctyNocniTyden,
                    stav,
                    token);

                Interlocked.Increment(ref stav.ZpracovaneUkoly);
            }

            stav.Stav = token.IsCancellationRequested ? "Ukončeno" : "Dokončeno";
        }
        catch (OperationCanceledException)
        {
            stav.Stav = "Ukončeno";
        }
        catch (Exception ex)
        {
            stav.Stav = "Chyba";
            _logger.Zapis($"VLAKNO-{stav.IdVlakna}", $"NEOČEKÁVANÁ CHYBA: {ex.Message}");
        }

        _logger.Zapis($"VLAKNO-{stav.IdVlakna}",
            $"Vlákno skončilo ({stav.Stav}). Úkoly: {stav.ZpracovaneUkoly}, Stavy: {stav.ProhledaneStavy}, Řešení: {stav.NalezeneRozpisy}");
    }

    /// <summary>
    /// Rekurzivní prohledávání s návratem (backtracking) od zadaného slotu až do konce období.
    /// </summary>
    private void HledejRekurzivne(
        int slot,
        int[][] rozpis,
        int[] poctySmen,
        int[,] poctyTyden,
        int[,] poctyDenniTyden,
        int[,] poctyNocniTyden,
        StavVlakna stav,
        CancellationToken token)
    {
        if (token.IsCancellationRequested) return;

        // Kontrola pauzy a timeoutu
        ZkontrolujPauzuATimeout(stav, token);
        if (token.IsCancellationRequested) return;

        var pravidla = _pravidla!;
        var konfig = _konfig!;

        // Pokud jsme zaplnili všechny směny, našli jsme kompletní přípustný rozpis!
        if (slot == pravidla.CelkemSlotu)
        {
            ZpracujNalezeneReseni(rozpis, stav);
            return;
        }

        Interlocked.Increment(ref stav.ProhledaneStavy);

        // Najdeme všechny lékaře, kteří mohou na tento slot
        int potrebnyPocet = pravidla.PotrebnyPocetProSlot[slot];
        var dostupni = pravidla.DostupniLekariProSlot[slot];
        var kandidati = new List<int>(dostupni.Count);

        for (int i = 0; i < dostupni.Count; i++)
        {
            int lekarIdx = dostupni[i];
            if (pravidla.MuzeLekarNaSlot(lekarIdx, slot, rozpis, poctySmen, poctyTyden))
                kandidati.Add(lekarIdx);
        }

        if (kandidati.Count < potrebnyPocet)
            return;

        // Vygenerujeme všechny unikátní týmy o velikosti potrebnyPocet
        int[] vybranyTym = new int[potrebnyPocet];
        int tyden = (slot / 2) / 7;
        bool jeNocni = (slot % 2 == 1);

        VyberKombinaciLekaru(0, 0, kandidati, vybranyTym, () =>
        {
            if (token.IsCancellationRequested) return;

            if (!pravidla.JeTymPlatnyProSlot(vybranyTym, slot))
                return;

            // Přiřadíme tým do rozpisu a aktualizujeme čítače
            rozpis[slot] = vybranyTym;
            AktualizujPocty(vybranyTym, tyden, jeNocni, +1, poctySmen, poctyTyden, poctyDenniTyden, poctyNocniTyden);

            // Ořezání: pokračujeme jen pokud lze stále splnit minima směn všech lékařů
            if (pravidla.LzeSplnitMinimaPoSlotu(slot, vybranyTym, poctySmen, poctyTyden, poctyDenniTyden, poctyNocniTyden))
            {
                HledejRekurzivne(slot + 1, rozpis, poctySmen, poctyTyden, poctyDenniTyden, poctyNocniTyden, stav, token);
            }

            // Návrat (backtrack) – vrátíme čítače a uvolníme slot pro další kombinaci
            AktualizujPocty(vybranyTym, tyden, jeNocni, -1, poctySmen, poctyTyden, poctyDenniTyden, poctyNocniTyden);
            rozpis[slot] = null!;
        });
    }

    private void ZpracujNalezeneReseni(int[][] rozpis, StavVlakna stav)
    {
        var konfig = _konfig!;
        var pravidla = _pravidla!;

        // V režimu LIMIT hlídáme přesný limit pod zámkem, abychom nikdy neuložili více než N řešení
        lock (_zamekVysledku)
        {
            if (konfig.Rezim == RezimVyhledavani.LIMIT && _celkemNalezeno >= konfig.LimitReseni)
            {
                _cts?.Cancel();
                return;
            }

            long cislo = Interlocked.Increment(ref _celkemNalezeno);
            Interlocked.Increment(ref stav.NalezeneRozpisy);

            if (UlozenaReseni.Count < konfig.MaxUlozenychReseni)
            {
                // Musíme udělat hlubokou kopii, protože vlákno bude pole rozpis dále měnit
                var kopieSmen = new int[pravidla.CelkemSlotu][];
                for (int s = 0; s < pravidla.CelkemSlotu; s++)
                {
                    kopieSmen[s] = (int[])rozpis[s].Clone();
                }

                UlozenaReseni.Add(new NalezenyRozpis
                {
                    CisloReseni = cislo,
                    CisloVlakna = stav.IdVlakna,
                    Smeny = kopieSmen,
                    SplnenePreference = pravidla.SpocitejSplnenePreference(kopieSmen)
                });
            }

            if (cislo <= 10 || cislo % 1000 == 0)
            {
                _logger.Zapis($"VLAKNO-{stav.IdVlakna}", $"Nalezen platný rozpis #{cislo}.");
            }

            if (konfig.Rezim == RezimVyhledavani.LIMIT && cislo >= konfig.LimitReseni)
            {
                _logger.Zapis("RESIC", $"Dosažen limit {konfig.LimitReseni} řešení. Zastavuji ostatní vlákna.");
                _cts?.Cancel();
            }
        }
    }

    private void ZkontrolujPauzuATimeout(StavVlakna stav, CancellationToken token)
    {
        // Pokud je režim TIMEOUT a čas vypršel, zrušíme výpočet
        if (_konfig!.Rezim == RezimVyhledavani.TIMEOUT && _stopky.Elapsed.TotalSeconds >= _konfig.TimeoutSekundy)
        {
            if (!_cts!.IsCancellationRequested)
            {
                _logger.Zapis("RESIC", $"Vypršel časový limit {_konfig.TimeoutSekundy} s (TIMEOUT).");
                _cts.Cancel();
            }
            return;
        }

        // Pokud je aktivní PAUZA, vlákno se uspí dokud nepřijde RESUME nebo STOP
        if (!_pauzaEvent.IsSet)
        {
            stav.Stav = "Pozastaveno";
            _logger.Zapis($"VLAKNO-{stav.IdVlakna}", "Vlákno pozastaveno.");
            _pauzaEvent.Wait(token);
            stav.Stav = "Pracuje";
            _logger.Zapis($"VLAKNO-{stav.IdVlakna}", "Vlákno pokračuje (RESUME).");
        }
    }

    private void CekejNaDokonceni()
    {
        foreach (var v in _vlakna)
        {
            v.Join();
        }

        _stopky.Stop();
        Bezi = false;
        Pozastaveno = false;

        var konfig = _konfig!;
        if (konfig.Rezim == RezimVyhledavani.TIMEOUT && _stopky.Elapsed.TotalSeconds >= konfig.TimeoutSekundy)
            PosledniStav = $"Dokončeno (vypršel TIMEOUT {konfig.TimeoutSekundy} s)";
        else if (konfig.Rezim == RezimVyhledavani.LIMIT && CelkemNalezeno >= konfig.LimitReseni)
            PosledniStav = $"Dokončeno (dosažen LIMIT {konfig.LimitReseni} řešení)";
        else if (_cts != null && _cts.IsCancellationRequested)
            PosledniStav = "Zastaveno";
        else
            PosledniStav = "Dokončeno (prohledán celý prostor řešení)";

        _logger.Zapis("RESIC", $"Výpočet skončil: {PosledniStav} | Nalezeno celkem: {CelkemNalezeno} | Čas: {_stopky.Elapsed.TotalSeconds:F2} s");

        // Automaticky uložíme nalezené rozpisy do čitelného textového souboru pro lékaře
        if (UlozenaReseni.Count > 0)
        {
            PosledniSouborVysledku = Vystup.UlozVysledkyDoSouboru(konfig, _pravidla!, UlozenaReseni, CelkemNalezeno, _stopky.Elapsed);
            _logger.Zapis("RESIC", $"Výsledky uloženy do souboru: {PosledniSouborVysledku}");
        }
    }

    // --- Pomocné statické metody ---

    private static List<int[]> NajdiPlatneTymyProSlot(
        KontrolaPravidel pravidla,
        int slot,
        int[][] rozpis,
        int[] poctySmen,
        int[,] poctyTyden)
    {
        var vysledek = new List<int[]>();
        int potrebnyPocet = pravidla.PotrebnyPocetProSlot[slot];
        var dostupni = pravidla.DostupniLekariProSlot[slot];
        var kandidati = new List<int>();

        foreach (int l in dostupni)
        {
            if (pravidla.MuzeLekarNaSlot(l, slot, rozpis, poctySmen, poctyTyden))
                kandidati.Add(l);
        }

        if (kandidati.Count < potrebnyPocet)
            return vysledek;

        var aktualni = new int[potrebnyPocet];
        VyberKombinaciLekaru(0, 0, kandidati, aktualni, () =>
        {
            if (pravidla.JeTymPlatnyProSlot(aktualni, slot))
                vysledek.Add((int[])aktualni.Clone());
        });

        return vysledek;
    }

    /// <summary>
    /// Rekurzivně vygeneruje všechny k-prvkové kombinace z kandidátů (bez opakování a bez duplicitního pořadí).
    /// </summary>
    private static void VyberKombinaciLekaru(int startIdx, int hloubka, List<int> kandidati, int[] vybrano, Action akce)
    {
        if (hloubka == vybrano.Length)
        {
            akce();
            return;
        }

        int zbyvaVybrat = vybrano.Length - hloubka;
        for (int i = startIdx; i <= kandidati.Count - zbyvaVybrat; i++)
        {
            vybrano[hloubka] = kandidati[i];
            VyberKombinaciLekaru(i + 1, hloubka + 1, kandidati, vybrano, akce);
        }
    }

    private static void SpocitejStatistiky(
        int[][] rozpis,
        int pocetVyplnenychSlotu,
        int pocetLekaru,
        int pocetTydnu,
        out int[] poctySmen,
        out int[,] poctyTyden,
        out int[,] poctyDenniTyden,
        out int[,] poctyNocniTyden)
    {
        poctySmen = new int[pocetLekaru];
        poctyTyden = new int[pocetLekaru, pocetTydnu];
        poctyDenniTyden = new int[pocetLekaru, pocetTydnu];
        poctyNocniTyden = new int[pocetLekaru, pocetTydnu];

        for (int s = 0; s < pocetVyplnenychSlotu; s++)
        {
            int tyden = (s / 2) / 7;
            bool jeNocni = (s % 2 == 1);
            AktualizujPocty(rozpis[s], tyden, jeNocni, +1, poctySmen, poctyTyden, poctyDenniTyden, poctyNocniTyden);
        }
    }

    private static void AktualizujPocty(
        int[] tym,
        int tyden,
        bool jeNocni,
        int zmena,
        int[] poctySmen,
        int[,] poctyTyden,
        int[,] poctyDenniTyden,
        int[,] poctyNocniTyden)
    {
        for (int i = 0; i < tym.Length; i++)
        {
            int l = tym[i];
            poctySmen[l] += zmena;
            poctyTyden[l, tyden] += zmena;
            if (jeNocni)
                poctyNocniTyden[l, tyden] += zmena;
            else
                poctyDenniTyden[l, tyden] += zmena;
        }
    }
}
