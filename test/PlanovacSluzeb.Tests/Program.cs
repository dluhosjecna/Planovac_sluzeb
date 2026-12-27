// Autor: Michael Dluhoš
// Popis: Automatické testy správnosti všech 5 scénářů (VO1-R5X), paralelismu bez duplicit,
//        režimů BEZ_OMEZENI / LIMIT / TIMEOUT, pauzy a validace chybných konfigurací.

using System.Text;
using System.Text.Json;
using PlanovacSluzeb;

Console.OutputEncoding = Encoding.UTF8;

int proslo = 0;
int selhalo = 0;

string korenProjektu = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
string slozkaConfig = Path.Combine(korenProjektu, "config");
string slozkaLoguTestu = Path.Combine(AppContext.BaseDirectory, "test_logs");

var jsonVolby = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true
};

Konfigurace Nacti(string nazev)
{
    string cesta = Path.Combine(slozkaConfig, nazev);
    return JsonSerializer.Deserialize<Konfigurace>(File.ReadAllText(cesta), jsonVolby)!;
}

void Test(string nazev, Action akce)
{
    try
    {
        akce();
        Console.WriteLine($"[OK]    {nazev}");
        proslo++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[CHYBA] {nazev} -> {ex.Message}");
        selhalo++;
    }
}

void Over(bool podminka, string zprava)
{
    if (!podminka) throw new Exception(zprava);
}

// Ověří, že všechna uložená řešení jsou vzájemně odlišná (žádné duplicity mezi vlákny)
void OverBezDuplicit(List<NalezenyRozpis> reseni)
{
    var kody = new HashSet<string>();
    foreach (var r in reseni)
    {
        string podpis = string.Join("|", r.Smeny.Select(s => string.Join(",", s.OrderBy(x => x))));
        Over(kody.Add(podpis), $"Nalezen duplicitní rozpis: {podpis}");
    }
}

// 1. VO1 - přesně 4 platné rozpisy (2 možnosti v pondělí × 2 možnosti v úterý)
Test("VO1 - přesně 4 unikátní řešení na 4 vláknech", () =>
{
    using var log = new Logger(slozkaLoguTestu);
    var resic = new ParalelniResic(log);
    var konfig = Nacti("VO1_jednoduce.json");

    Over(resic.Spust(konfig), "Spuštění selhalo");
    resic.CekejDoKonce();

    Over(resic.CelkemNalezeno == 4, $"Očekávána 4 řešení, nalezeno {resic.CelkemNalezeno}");
    OverBezDuplicit(resic.UlozenaReseni);
});

// 2. VT2 - shoda počtu řešení při 1 vlákně vs. 4 vláknech (důkaz správnosti paralelismu!)
Test("VT2 - stejný přesný počet řešení při 1 vlákně a 4 vláknech", () =>
{
    using var log = new Logger(slozkaLoguTestu);

    var konfig1 = Nacti("VT2_dostupnost.json");
    konfig1.PocetVlaken = 1;
    var resic1 = new ParalelniResic(log);
    resic1.Spust(konfig1);
    resic1.CekejDoKonce();

    var konfig4 = Nacti("VT2_dostupnost.json");
    konfig4.PocetVlaken = 4;
    var resic4 = new ParalelniResic(log);
    resic4.Spust(konfig4);
    resic4.CekejDoKonce();

    Console.WriteLine($"        (VT2 nalezeno celkem {resic4.CelkemNalezeno} rozpisů za {resic4.UplynulyCas.TotalSeconds:F2} s na 4 vláknech vs {resic1.UplynulyCas.TotalSeconds:F2} s na 1 vlákně)");
    Over(resic4.CelkemNalezeno > 0, "VT2 musí mít alespoň jedno řešení");
    Over(resic1.CelkemNalezeno == resic4.CelkemNalezeno,
        $"Rozdíl 1 vlákno ({resic1.CelkemNalezeno}) vs 4 vlákna ({resic4.CelkemNalezeno})!");
    OverBezDuplicit(resic4.UlozenaReseni);
});

// 3. VU3 - přesně 10 různých řešení v režimu LIMIT a kontrola kvalifikací + vztahů
Test("VU3 - režim LIMIT N=10, kvalifikace a vztahy mezi lékaři", () =>
{
    using var log = new Logger(slozkaLoguTestu);
    var resic = new ParalelniResic(log);
    var konfig = Nacti("VU3_kvalifikace.json");

    resic.Spust(konfig);
    resic.CekejDoKonce();

    Over(resic.CelkemNalezeno == 10, $"Očekáváno 10 řešení, nalezeno {resic.CelkemNalezeno}");
    Over(resic.UlozenaReseni.Count == 10, "Má být uloženo 10 řešení");
    OverBezDuplicit(resic.UlozenaReseni);

    // Zkontrolujeme pravidla v každém nalezeném rozpisu
    int idxBarbora = 1, idxCyril = 2, idxDavid = 3, idxAdam = 0, idxGabriela = 6, idxHana = 7;
    foreach (var r in resic.UlozenaReseni)
    {
        for (int s = 0; s < r.Smeny.Length; s++)
        {
            var tym = r.Smeny[s];
            Over(tym.Length == 2, "Na každé směně musí být 2 lékaři");
            Over(!(tym.Contains(idxBarbora) && tym.Contains(idxCyril)), "Barbora a Cyril nesmí sloužit spolu");
            if (tym.Contains(idxDavid))
                Over(tym.Contains(idxAdam) || tym.Contains(idxGabriela), "David musí mít Adama nebo Gabrielu");
            if (s % 2 == 1)
                Over(!tym.Contains(idxHana), "Hana smí jen na denní směny");
        }
    }
});

// 4. O4V - 4 týdny, 10 lékařů, 1 přípustný rozpis
Test("O4V - 4 týdny, víkendová pravidla, dovolená, max 3 dny v řadě, min 1 denní/týden", () =>
{
    using var log = new Logger(slozkaLoguTestu);
    var resic = new ParalelniResic(log);
    var konfig = Nacti("O4V_ctyri_tydny.json");

    resic.Spust(konfig);
    resic.CekejDoKonce();

    Over(resic.CelkemNalezeno == 1, $"Očekáváno 1 řešení, nalezeno {resic.CelkemNalezeno}");
    var rozpis = resic.UlozenaReseni[0];

    // Kontrola Davida (index 3): max 8 směn celkem
    int davidSmeny = rozpis.Smeny.Count(s => s.Contains(3));
    Over(davidSmeny <= 8, $"David má {davidSmeny} směn (max 8)");

    // Kontrola Hany (index 7): každý z 4 týdnů alespoň 1 denní služba
    for (int t = 0; t < 4; t++)
    {
        int hanaDennich = 0;
        for (int d = t * 7; d < (t + 1) * 7; d++)
            if (rozpis.Smeny[d * 2].Contains(7)) hanaDennich++;
        Over(hanaDennich >= 1, $"Hana nemá denní službu v týdnu {t + 1}");
    }
});

// 5. R5X - nedostatek personálu v pátek -> 0 řešení a jasný důvod
Test("R5X - detekce nemožného rozpisu (nedostatek lékařů v pátek)", () =>
{
    using var log = new Logger(slozkaLoguTestu);
    var resic = new ParalelniResic(log);
    var konfig = Nacti("R5X_nedostatek.json");

    resic.Spust(konfig);
    resic.CekejDoKonce();

    Over(resic.CelkemNalezeno == 0, $"Očekáváno 0 řešení, nalezeno {resic.CelkemNalezeno}");
    Over(resic.ProblemySplnitelnosti.Count > 0, "Měla se nahlásit příčina nesplnitelnosti pro den 5");
});

// 6. Režim TIMEOUT + Pauza / Resume
Test("Režim TIMEOUT a funkce PAUZA / RESUME", () =>
{
    using var log = new Logger(slozkaLoguTestu);
    var resic = new ParalelniResic(log);
    var konfig = Nacti("VU3_kvalifikace.json");
    konfig.Rezim = RezimVyhledavani.TIMEOUT;
    konfig.TimeoutSekundy = 1;

    resic.Spust(konfig);
    Thread.Sleep(150);
    resic.Pauza();
    Over(resic.Pozastaveno, "Řešič má být pozastaven");
    Thread.Sleep(200);
    resic.Resume();
    Over(!resic.Pozastaveno, "Řešič má pokračovat po RESUME");
    resic.CekejDoKonce();

    Over(resic.CelkemNalezeno > 0, "Za 1 sekundu v VU3 se musí najít řada řešení");
});

// 7. Validace chybné konfigurace
Test("Validace odhalí neplatnou konfiguraci (neznámý lékař, 0 vláken)", () =>
{
    var spatna = new Konfigurace
    {
        PocetDnu = 0,
        PocetVlaken = 0,
        Lekari = new List<Lekar> { new() { Jmeno = "Adam" } },
        Vztahy = new VztahyLekaru { ZakazSpolecne = new() { new() { "Adam", "Neexistujici" } } }
    };

    var chyby = KontrolaPravidel.OverKonfiguraci(spatna);
    Over(chyby.Count >= 3, $"Očekávány alespoň 3 chyby, nalezeno {chyby.Count}");
});

// 8. Výkaz hodin pro účtárnu (něco navíc) + export do CSV
Test("Výkaz hodin pro účtárnu – součty hodin, víkendy, přesčasy a export do CSV", () =>
{
    using var log = new Logger(slozkaLoguTestu);
    var resic = new ParalelniResic(log);
    var konfig = Nacti("O4V_ctyri_tydny.json");

    resic.Spust(konfig);
    resic.CekejDoKonce();

    Over(resic.UlozenaReseni.Count == 1, "O4V musí mít 1 uložené řešení");
    var pravidla = new KontrolaPravidel(konfig);
    var reseni = resic.UlozenaReseni[0];

    var radky = VykazHodin.SpocitejVykaz(konfig, pravidla, reseni);
    Over(radky.Count == konfig.Lekari.Count, "Počet řádků výkazu musí odpovídat počtu lékařů");

    // Za 4 týdny: 20 všedních dnů × (3 denní + 2 noční) + 8 víkendových dnů × (2 denní + 2 noční) = 100 + 32 = 132 směn × 12 h = 1584 h
    int soucetHodin = radky.Sum(r => r.CelkemHodin);
    Over(soucetHodin == 1584, $"Očekáváno 1584 celkových hodin, spočítáno {soucetHodin}");

    // Víkendové hodiny: 8 víkendových dnů × 4 lékaři za den × 12 h = 384 h
    int soucetVikendu = radky.Sum(r => r.VikendoveHodin);
    Over(soucetVikendu == 384, $"Očekáváno 384 víkendových hodin, spočítáno {soucetVikendu}");

    // Kontrola polovičního úvazku Davida (4 týdny × 40 h × 0.5 = 80 h fond)
    var david = radky.First(r => r.Jmeno == "David");
    Over(david.FondHodin == 80, $"David má mít fond 80 h, ale má {david.FondHodin} h");
    Over(david.PrescasHodin == Math.Max(0, david.CelkemHodin - 80), "Chybný výpočet přesčasů Davida");

    // Kontrola exportu do CSV
    string csvCesta = VykazHodin.UlozVykazCsv(konfig, pravidla, reseni);
    Over(File.Exists(csvCesta), "CSV soubor výkazu nebyl vytvořen");
    string obsahCsv = File.ReadAllText(csvCesta, Encoding.UTF8);
    Over(obsahCsv.Contains("Lekar;Uvazek;PocetSmen;"), "Chybí hlavička CSV");
    Over(obsahCsv.Contains("David;"), "V CSV chybí řádek Davida");
});

// 9. Rozporná pravidla, etická varování a výjimka pro konkrétní den (PozadavkyDnu)
Test("Rozporná pravidla (Min > Max), etická varování a výjimka pro konkrétní den", () =>
{
    var rozporna = new Konfigurace
    {
        PocetDnu = 3,
        PocetVlaken = 2,
        Pravidla = new GlobalniPravidla { MaxSmenZaDen = 2, ZakazDenniPoNocni = false },
        Lekari = new List<Lekar>
        {
            new() { Jmeno = "Adam", MinSmenCelkem = 5, MaxSmenCelkem = 2, Uvazek = 0 }
        }
    };

    var chyby = KontrolaPravidel.OverKonfiguraci(rozporna);
    Over(chyby.Count >= 2, $"Očekávány alespoň 2 chyby (Min > Max a Uvazek <= 0), nalezeno {chyby.Count}");

    var varovani = KontrolaPravidel.OverEtickaVarovani(rozporna);
    Over(varovani.Count >= 2, $"Očekávána alespoň 2 etická varování (MaxSmenZaDen > 1 a vypnutý ZakazDenniPoNocni), nalezeno {varovani.Count}");

    // Ověříme výjimku počtu lékařů pro konkrétní den (PozadavkyDnu) na šabloně
    using var log = new Logger(slozkaLoguTestu);
    var sablona = Nacti("sablona.json");
    var resic = new ParalelniResic(log);
    Over(resic.Spust(sablona), "Spuštění šablony selhalo");
    resic.CekejDoKonce();
    Over(resic.ZiskejUlozenaReseni().Count > 0, "Šablona musí najít alespoň 1 platný rozpis");
});

Console.WriteLine();
Console.WriteLine($"Výsledek testů: {proslo} prošlo, {selhalo} selhalo.");
Environment.Exit(selhalo == 0 ? 0 : 1);
