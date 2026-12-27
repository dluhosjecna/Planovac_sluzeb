// Autor: Michael Dluhoš
// Popis: Validace konfigurace a kontrola všech pravidel plánování služeb lékařů.

namespace PlanovacSluzeb;

public class KontrolaPravidel
{
    public Konfigurace Konfig { get; }
    public int CelkemSlotu { get; }
    public int PocetLekaru { get; }
    public int PocetTydnu { get; }

    // Předpočítaná data pro rychlou a přehlednou kontrolu během vyhledávání
    public int[] PotrebnyPocetProSlot { get; }
    public List<int>[] DostupniLekariProSlot { get; }
    public bool[,] JeLekarDostupnyVeSlotu { get; }

    // Předpočítané horní odhady zbývajících směn pro rychlé ořezávání (pruning)
    public int[,] MaxSmenOdDne { get; }
    public int[,] MaxSmenOdDneVTydnu { get; }
    public int[,] MaxDennichOdDneVTydnu { get; }
    public int[,] MaxNocnichOdDneVTydnu { get; }

    // Vztahy převedené ze jmen na číselné indexy lékařů
    private readonly List<(int A, int B)> _zakazSpolecne = new();
    private readonly List<(int A, int B)> _pouzeVikend = new();
    private readonly List<(int Lekar, int[] Kolegove)> _vyzadujeKolegu = new();

    private static readonly string[] NazvyDnu = { "Po", "Út", "St", "Čt", "Pá", "So", "Ne" };

    public KontrolaPravidel(Konfigurace konfig)
    {
        Konfig = konfig;
        CelkemSlotu = konfig.PocetDnu * 2;
        PocetLekaru = konfig.Lekari.Count;
        PocetTydnu = (konfig.PocetDnu + 6) / 7;

        PotrebnyPocetProSlot = new int[CelkemSlotu];
        DostupniLekariProSlot = new List<int>[CelkemSlotu];
        JeLekarDostupnyVeSlotu = new bool[PocetLekaru, CelkemSlotu];

        MaxSmenOdDne = new int[PocetLekaru, konfig.PocetDnu + 1];
        MaxSmenOdDneVTydnu = new int[PocetLekaru, konfig.PocetDnu + 1];
        MaxDennichOdDneVTydnu = new int[PocetLekaru, konfig.PocetDnu + 1];
        MaxNocnichOdDneVTydnu = new int[PocetLekaru, konfig.PocetDnu + 1];

        PredpocitejVztahy();
        PredpocitejDostupnost();
        PredpocitejHorniOdhady();
    }

    /// <summary>
    /// Ověří, zda je vstupní konfigurace formálně v pořádku (žádné chybné hodnoty ani neexistující jména).
    /// </summary>
    public static List<string> OverKonfiguraci(Konfigurace k)
    {
        var chyby = new List<string>();

        if (k.PocetDnu < 1)
            chyby.Add("Počet dnů musí být alespoň 1.");
        if (k.PocatecniDenVTydnu < 0 || k.PocatecniDenVTydnu > 6)
            chyby.Add("Počáteční den v týdnu musí být v rozsahu 0 (Po) až 6 (Ne).");
        if (k.PocetVlaken < 1)
            chyby.Add("Počet vláken musí být alespoň 1.");
        if (k.Rezim == RezimVyhledavani.LIMIT && k.LimitReseni < 1)
            chyby.Add("V režimu LIMIT musí být LimitReseni alespoň 1.");
        if (k.Rezim == RezimVyhledavani.TIMEOUT && k.TimeoutSekundy < 1)
            chyby.Add("V režimu TIMEOUT musí být TimeoutSekundy alespoň 1.");
        if (k.Lekari.Count == 0)
            chyby.Add("Seznam lékařů nesmí být prázdný.");
        if (k.Pozadavky.PocetLekaruDenni < 0 || k.Pozadavky.PocetLekaruNocni < 0)
            chyby.Add("Počet lékařů na směně nemůže být záporný.");
        if (k.Pravidla.MaxSmenZaDen < 1)
            chyby.Add("MaxSmenZaDen musí být alespoň 1.");
        if (k.FondHodinZaTyden < 1)
            chyby.Add("FondHodinZaTyden musí být alespoň 1.");

        // Kontrola duplicitních jmen a rozporných pravidel u jednotlivých lékařů
        var jmena = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in k.Lekari)
        {
            if (string.IsNullOrWhiteSpace(l.Jmeno))
                chyby.Add("Každý lékař musí mít vyplněné jméno.");
            else if (!jmena.Add(l.Jmeno))
                chyby.Add($"Duplicitní jméno lékaře: {l.Jmeno}.");

            if (l.Uvazek <= 0)
                chyby.Add($"Lékař {l.Jmeno} musí mít kladný úvazek (Uvazek > 0).");
            if (l.MinSmenCelkem.HasValue && l.MaxSmenCelkem.HasValue && l.MinSmenCelkem > l.MaxSmenCelkem)
                chyby.Add($"Lékař {l.Jmeno} má rozporné limity: MinSmenCelkem ({l.MinSmenCelkem}) > MaxSmenCelkem ({l.MaxSmenCelkem}).");
            if (l.MinSmenZaTyden.HasValue && l.MaxSmenZaTyden.HasValue && l.MinSmenZaTyden > l.MaxSmenZaTyden)
                chyby.Add($"Lékař {l.Jmeno} má rozporné týdenní limity: MinSmenZaTyden ({l.MinSmenZaTyden}) > MaxSmenZaTyden ({l.MaxSmenZaTyden}).");
            foreach (var ob in l.OmezeniSmenyPoDnech)
            {
                if (ob.OdDne > ob.DoDne)
                    chyby.Add($"Lékař {l.Jmeno} má neplatné období směn: OdDne ({ob.OdDne}) > DoDne ({ob.DoDne}).");
            }
        }

        // Kontrola jmen ve vztazích
        foreach (var dvojice in k.Vztahy.ZakazSpolecne)
        {
            if (dvojice.Count != 2 || !jmena.Contains(dvojice[0]) || !jmena.Contains(dvojice[1]))
                chyby.Add($"Neplatná dvojice v ZakazSpolecne: [{string.Join(", ", dvojice)}].");
        }

        foreach (var dvojice in k.Vztahy.PouzeSpolecneOVikendu)
        {
            if (dvojice.Count != 2 || !jmena.Contains(dvojice[0]) || !jmena.Contains(dvojice[1]))
                chyby.Add($"Neplatná dvojice v PouzeSpolecneOVikendu: [{string.Join(", ", dvojice)}].");
        }

        foreach (var p in k.Vztahy.VyzadujeKolegu)
        {
            if (!jmena.Contains(p.Lekar))
                chyby.Add($"Neznámý lékař ve VyzadujeKolegu: {p.Lekar}.");
            foreach (var kolega in p.JednohoZ)
            {
                if (!jmena.Contains(kolega))
                    chyby.Add($"Neznámý kolega '{kolega}' u lékaře {p.Lekar} ve VyzadujeKolegu.");
            }
        }

        return chyby;
    }

    /// <summary>
    /// Vrátí upozornění na eticky nebo zdravotně rizikové kombinace pravidel (výpočet neblokují, jen varují uživatele).
    /// </summary>
    public static List<string> OverEtickaVarovani(Konfigurace k)
    {
        var varovani = new List<string>();

        if (k.Pravidla.MaxSmenZaDen > 1)
            varovani.Add("MaxSmenZaDen > 1: lékař může pracovat 24 hodin v kuse (denní i noční v jeden den).");

        if (!k.Pravidla.ZakazDenniPoNocni && k.PocetDnu > 1)
            varovani.Add("ZakazDenniPoNocni je vypnutý: lékař může nastoupit na denní službu ihned po noční (24 h bez pauzy).");

        if (!k.Pravidla.MaxDnuZaSebou.HasValue && k.PocetDnu > 7)
            varovani.Add("Není nastaven globální limit MaxDnuZaSebou: lékař může teoreticky pracovat mnoho dnů bez dne volna.");

        foreach (var l in k.Lekari)
        {
            if (l.MinSmenZaTyden.HasValue && l.MinSmenZaTyden.Value * 12 > 60)
                varovani.Add($"Lékař {l.Jmeno} má požadované minimum {l.MinSmenZaTyden.Value * 12} h/týden (přesahuje 60 h).");
        }

        return varovani;
    }

    /// <summary>
    /// Rychlá kontrola před zahájením výpočtu: odhalí zjevně nesplnitelné dny nebo požadavky (např. scénář R5X).
    /// </summary>
    public List<string> OverSplnitelnost()
    {
        var problemy = new List<string>();

        for (int den = 0; den < Konfig.PocetDnu; den++)
        {
            int slotDenni = den * 2;
            int slotNocni = den * 2 + 1;
            int potrDenni = PotrebnyPocetProSlot[slotDenni];
            int potrNocni = PotrebnyPocetProSlot[slotNocni];
            string nazevDne = NazevDne(den);

            if (DostupniLekariProSlot[slotDenni].Count < potrDenni)
            {
                problemy.Add($"Den {den + 1} ({nazevDne}) denní: potřeba {potrDenni} lékařů, ale dostupní jsou jen {DostupniLekariProSlot[slotDenni].Count}.");
            }

            if (DostupniLekariProSlot[slotNocni].Count < potrNocni)
            {
                problemy.Add($"Den {den + 1} ({nazevDne}) noční: potřeba {potrNocni} lékařů, ale dostupní jsou jen {DostupniLekariProSlot[slotNocni].Count}.");
            }

            // Pokud lékař smí pracovat max 1 směnu denně, musíme mít dost různých lékařů na denní + noční dohromady
            if (Konfig.Pravidla.MaxSmenZaDen == 1)
            {
                var dostupniZaDen = new HashSet<int>(DostupniLekariProSlot[slotDenni]);
                dostupniZaDen.UnionWith(DostupniLekariProSlot[slotNocni]);
                int potrCelkem = potrDenni + potrNocni;

                if (dostupniZaDen.Count < potrCelkem)
                {
                    problemy.Add($"Den {den + 1} ({nazevDne}): pro denní ({potrDenni}) a noční ({potrNocni}) službu je potřeba {potrCelkem} různých lékařů, ale dostupní jsou jen {dostupniZaDen.Count}.");
                }
            }
        }

        // Kontrola, zda každý lékař s minimem směn vůbec může pracovat dostatečný počet dnů
        for (int i = 0; i < PocetLekaru; i++)
        {
            var lekar = Konfig.Lekari[i];
            if (lekar.MinSmenCelkem.HasValue && MaxSmenOdDne[i, 0] < lekar.MinSmenCelkem.Value)
            {
                problemy.Add($"Lékař {lekar.Jmeno} má mít alespoň {lekar.MinSmenCelkem.Value} směn, ale může odsloužit maximálně {MaxSmenOdDne[i, 0]}.");
            }
        }

        return problemy;
    }

    public int DenVTydnu(int den) => (Konfig.PocatecniDenVTydnu + den) % 7;

    public bool JeVikend(int den)
    {
        int d = DenVTydnu(den);
        return d == 5 || d == 6; // So nebo Ne
    }

    public string NazevDne(int den) => NazvyDnu[DenVTydnu(den)];

    /// <summary>
    /// Zkontroluje, zda může konkrétní lékař nastoupit na zadaný slot vzhledem k dosavadnímu rozpisu.
    /// </summary>
    public bool MuzeLekarNaSlot(
        int lekarIdx,
        int slot,
        int[][] rozpis,
        int[] poctySmen,
        int[,] poctySmenVTydnu)
    {
        var lekar = Konfig.Lekari[lekarIdx];
        int den = slot / 2;
        bool jeNocni = (slot % 2 == 1);
        int tyden = den / 7;

        // 1. Max směn celkem
        if (lekar.MaxSmenCelkem.HasValue && poctySmen[lekarIdx] >= lekar.MaxSmenCelkem.Value)
            return false;

        // 2. Max směn za týden
        if (lekar.MaxSmenZaTyden.HasValue && poctySmenVTydnu[lekarIdx, tyden] >= lekar.MaxSmenZaTyden.Value)
            return false;

        // 3. Max směn za jeden den (1 = nesmí na noční, pokud dnes už měl denní)
        if (jeNocni && Konfig.Pravidla.MaxSmenZaDen == 1 && JeVeSmenu(rozpis[slot - 1], lekarIdx))
            return false;

        // 4. Zákaz denní směny ihned po včerejší noční
        bool zakazPoNocni = lekar.ZakazDenniPoNocni ?? Konfig.Pravidla.ZakazDenniPoNocni;
        if (!jeNocni && den > 0 && zakazPoNocni && JeVeSmenu(rozpis[slot - 1], lekarIdx))
            return false;

        // 5. Zákaz dvou nočních směn bezprostředně po sobě
        bool zakazDveNocni = lekar.ZakazDveNocniPoSobe || Konfig.Pravidla.ZakazDveNocniPoSobe;
        if (jeNocni && den > 0 && zakazDveNocni && JeVeSmenu(rozpis[slot - 2], lekarIdx))
            return false;

        // 6. Maximální počet pracovních dnů v řadě za sebou
        int? maxDnu = lekar.MaxDnuZaSebou ?? Konfig.Pravidla.MaxDnuZaSebou;
        if (maxDnu.HasValue)
        {
            // Pokud už dnes lékař pracoval na denní, nepřibývá mu další nový pracovní den
            bool uzDnesPracoval = jeNocni && JeVeSmenu(rozpis[slot - 1], lekarIdx);
            if (!uzDnesPracoval)
            {
                int dnuZaSebou = 0;
                for (int d = den - 1; d >= 0; d--)
                {
                    if (JeVeSmenu(rozpis[d * 2], lekarIdx) || JeVeSmenu(rozpis[d * 2 + 1], lekarIdx))
                        dnuZaSebou++;
                    else
                        break;
                }

                if (dnuZaSebou >= maxDnu.Value)
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Zkontroluje týmová pravidla pro celou sestavenou směnu (kvalifikace a vztahy mezi lékaři).
    /// </summary>
    public bool JeTymPlatnyProSlot(int[] tym, int slot)
    {
        int den = slot / 2;
        bool jeNocni = (slot % 2 == 1);
        bool jeVikend = JeVikend(den);

        // 1. Požadované kvalifikace na směně
        foreach (var poz in Konfig.Pozadavky.PozadovaneKvalifikace)
        {
            if (poz.Smena.Equals("DENNI", StringComparison.OrdinalIgnoreCase) && jeNocni)
                continue;
            if (poz.Smena.Equals("NOCNI", StringComparison.OrdinalIgnoreCase) && !jeNocni)
                continue;

            int pocet = 0;
            foreach (int lekarIdx in tym)
            {
                if (MaKvalifikaci(lekarIdx, poz.Kvalifikace))
                    pocet++;
            }

            if (pocet < poz.MinPocet)
                return false;
        }

        // 2. Zákaz společné služby
        foreach (var (a, b) in _zakazSpolecne)
        {
            if (JeVeSmenu(tym, a) && JeVeSmenu(tym, b))
                return false;
        }

        // 3. Společná služba povolena jen o víkendech (ve všední den nesmí spolu)
        if (!jeVikend)
        {
            foreach (var (a, b) in _pouzeVikend)
            {
                if (JeVeSmenu(tym, a) && JeVeSmenu(tym, b))
                    return false;
            }
        }

        // 4. Podmínka vyžadovaného kolegy (např. David jen s Adamem nebo Gabrielou)
        foreach (var (lekar, kolegove) in _vyzadujeKolegu)
        {
            if (!JeVeSmenu(tym, lekar))
                continue;

            bool maKolegu = false;
            foreach (int k in kolegove)
            {
                if (JeVeSmenu(tym, k))
                {
                    maKolegu = true;
                    break;
                }
            }

            if (!maKolegu)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Zkontroluje, zda mají všichni lékaři stále šanci splnit svá minima směn (celková i týdenní).
    /// Pokud už to nejde, větev se okamžitě ořízne (zrychlí výpočet i tisíckrát).
    /// </summary>
    public bool LzeSplnitMinimaPoSlotu(
        int slot,
        int[] tymDnesnihoSlotu,
        int[] poctySmen,
        int[,] poctySmenVTydnu,
        int[,] poctyDennichVTydnu,
        int[,] poctyNocnichVTydnu)
    {
        int den = slot / 2;
        bool jeNocni = (slot % 2 == 1);
        int tyden = den / 7;
        int dalsiDen = den + 1;
        bool dalsiDenVeStejnemTydnu = dalsiDen < Konfig.PocetDnu && (dalsiDen / 7 == tyden);

        for (int i = 0; i < PocetLekaru; i++)
        {
            var lekar = Konfig.Lekari[i];

            // Může lékař ještě nastoupit dnes na noční? (platí jen pokud jsme právě přiřadili denní směnu)
            int muzeDnesNocni = 0;
            if (!jeNocni && JeLekarDostupnyVeSlotu[i, slot + 1])
            {
                bool pracovalDnesDenni = JeVeSmenu(tymDnesnihoSlotu, i);
                if (Konfig.Pravidla.MaxSmenZaDen >= 2 || !pracovalDnesDenni)
                    muzeDnesNocni = 1;
            }

            // Celkové minimum směn
            if (lekar.MinSmenCelkem.HasValue)
            {
                int maxZbyvajicich = MaxSmenOdDne[i, dalsiDen] + muzeDnesNocni;
                if (poctySmen[i] + maxZbyvajicich < lekar.MinSmenCelkem.Value)
                    return false;
            }

            // Týdenní minimum směn celkem
            if (lekar.MinSmenZaTyden.HasValue)
            {
                int zbyvaVTydnu = (dalsiDenVeStejnemTydnu ? MaxSmenOdDneVTydnu[i, dalsiDen] : 0) + muzeDnesNocni;
                if (poctySmenVTydnu[i, tyden] + zbyvaVTydnu < lekar.MinSmenZaTyden.Value)
                    return false;
            }

            // Týdenní minimum denních směn
            if (lekar.MinDennichZaTyden.HasValue)
            {
                int zbyvaDennich = dalsiDenVeStejnemTydnu ? MaxDennichOdDneVTydnu[i, dalsiDen] : 0;
                if (poctyDennichVTydnu[i, tyden] + zbyvaDennich < lekar.MinDennichZaTyden.Value)
                    return false;
            }

            // Týdenní minimum nočních směn
            if (lekar.MinNocnichZaTyden.HasValue)
            {
                int zbyvaNocnich = (dalsiDenVeStejnemTydnu ? MaxNocnichOdDneVTydnu[i, dalsiDen] : 0) + muzeDnesNocni;
                if (poctyNocnichVTydnu[i, tyden] + zbyvaNocnich < lekar.MinNocnichZaTyden.Value)
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Spočítá, kolik nepovinných preferencí (PreferovanaSmena) daný rozpis splnil.
    /// </summary>
    public int SpocitejSplnenePreference(int[][] rozpis)
    {
        int splneno = 0;
        for (int slot = 0; slot < CelkemSlotu; slot++)
        {
            string typSmeny = (slot % 2 == 0) ? "DENNI" : "NOCNI";
            foreach (int lekarIdx in rozpis[slot])
            {
                if (Konfig.Lekari[lekarIdx].PreferovanaSmena.Equals(typSmeny, StringComparison.OrdinalIgnoreCase))
                    splneno++;
            }
        }

        return splneno;
    }

    public static bool JeVeSmenu(int[]? smena, int lekarIdx)
    {
        if (smena == null) return false;
        for (int i = 0; i < smena.Length; i++)
        {
            if (smena[i] == lekarIdx)
                return true;
        }
        return false;
    }

    // --- Pomocné metody pro předvýpočet ---

    private void PredpocitejVztahy()
    {
        foreach (var d in Konfig.Vztahy.ZakazSpolecne)
        {
            int a = NajdiIndexLekare(d[0]);
            int b = NajdiIndexLekare(d[1]);
            if (a >= 0 && b >= 0)
                _zakazSpolecne.Add((a, b));
        }

        foreach (var d in Konfig.Vztahy.PouzeSpolecneOVikendu)
        {
            int a = NajdiIndexLekare(d[0]);
            int b = NajdiIndexLekare(d[1]);
            if (a >= 0 && b >= 0)
                _pouzeVikend.Add((a, b));
        }

        foreach (var p in Konfig.Vztahy.VyzadujeKolegu)
        {
            int l = NajdiIndexLekare(p.Lekar);
            var kolegove = p.JednohoZ.Select(NajdiIndexLekare).Where(x => x >= 0).ToArray();
            if (l >= 0 && kolegove.Length > 0)
                _vyzadujeKolegu.Add((l, kolegove));
        }
    }

    private void PredpocitejDostupnost()
    {
        for (int slot = 0; slot < CelkemSlotu; slot++)
        {
            int den = slot / 2;
            bool jeNocni = (slot % 2 == 1);
            bool jeVikend = JeVikend(den);
            string typSmeny = jeNocni ? "NOCNI" : "DENNI";

            // Určí potřebný počet lékařů: nejprve zkontroluje výjimku pro konkrétní den, pak víkend, pak výchozí hodnotu
            var vyjimkaDne = Konfig.Pozadavky.PozadavkyDnu.FirstOrDefault(p => p.Den == den + 1);
            if (jeNocni)
            {
                PotrebnyPocetProSlot[slot] = vyjimkaDne?.PocetLekaruNocni
                    ?? (jeVikend ? Konfig.Pozadavky.PocetLekaruNocniVikend : null)
                    ?? Konfig.Pozadavky.PocetLekaruNocni;
            }
            else
            {
                PotrebnyPocetProSlot[slot] = vyjimkaDne?.PocetLekaruDenni
                    ?? (jeVikend ? Konfig.Pozadavky.PocetLekaruDenniVikend : null)
                    ?? Konfig.Pozadavky.PocetLekaruDenni;
            }

            var dostupni = new List<int>();
            for (int i = 0; i < PocetLekaru; i++)
            {
                if (JeStatickyDostupny(Konfig.Lekari[i], den, jeNocni))
                {
                    dostupni.Add(i);
                    JeLekarDostupnyVeSlotu[i, slot] = true;
                }
            }

            // Lékaře, kteří tuto směnu preferují, dáme na začátek seznamu (rychleji najde lepší rozpis,
            // přitom stále projde všechny unikátní kombinace bez duplicit)
            dostupni.Sort((a, b) =>
            {
                bool prefA = Konfig.Lekari[a].PreferovanaSmena.Equals(typSmeny, StringComparison.OrdinalIgnoreCase);
                bool prefB = Konfig.Lekari[b].PreferovanaSmena.Equals(typSmeny, StringComparison.OrdinalIgnoreCase);
                if (prefA != prefB) return prefA ? -1 : 1;
                return a.CompareTo(b);
            });

            DostupniLekariProSlot[slot] = dostupni;
        }
    }

    private void PredpocitejHorniOdhady()
    {
        for (int i = 0; i < PocetLekaru; i++)
        {
            for (int den = Konfig.PocetDnu - 1; den >= 0; den--)
            {
                bool muzeDenni = JeLekarDostupnyVeSlotu[i, den * 2];
                bool muzeNocni = JeLekarDostupnyVeSlotu[i, den * 2 + 1];

                int zaDnesek = Konfig.Pravidla.MaxSmenZaDen == 1
                    ? ((muzeDenni || muzeNocni) ? 1 : 0)
                    : ((muzeDenni ? 1 : 0) + (muzeNocni ? 1 : 0));

                MaxSmenOdDne[i, den] = zaDnesek + MaxSmenOdDne[i, den + 1];

                bool stejnyTydenJakoDalsi = (den + 1 < Konfig.PocetDnu) && ((den + 1) / 7 == den / 7);
                MaxSmenOdDneVTydnu[i, den] = zaDnesek + (stejnyTydenJakoDalsi ? MaxSmenOdDneVTydnu[i, den + 1] : 0);
                MaxDennichOdDneVTydnu[i, den] = (muzeDenni ? 1 : 0) + (stejnyTydenJakoDalsi ? MaxDennichOdDneVTydnu[i, den + 1] : 0);
                MaxNocnichOdDneVTydnu[i, den] = (muzeNocni ? 1 : 0) + (stejnyTydenJakoDalsi ? MaxNocnichOdDneVTydnu[i, den + 1] : 0);
            }
        }
    }

    private bool JeStatickyDostupny(Lekar lekar, int den, bool jeNocni)
    {
        int cisloDne = den + 1;
        int denVTydnu = DenVTydnu(den);

        // Zakázané konkrétní dny (dovolená, konference)
        if (lekar.ZakazaneDny.Contains(cisloDne))
            return false;

        // Zakázané dny v týdnu
        foreach (string zakazany in lekar.ZakazaneDnyVTydnu)
        {
            if (PrevedDenVTydnu(zakazany) == denVTydnu)
                return false;
        }

        // Globální povolená směna lékaře
        if (!OdpovidaSmene(lekar.PovolenaSmena, jeNocni))
            return false;

        // Časově omezená směna (např. první 2 týdny jen denní)
        foreach (var obdobi in lekar.OmezeniSmenyPoDnech)
        {
            if (cisloDne >= obdobi.OdDne && cisloDne <= obdobi.DoDne)
            {
                if (!OdpovidaSmene(obdobi.PovolenaSmena, jeNocni))
                    return false;
            }
        }

        return true;
    }

    private static bool OdpovidaSmene(string povolena, bool jeNocni)
    {
        if (povolena.Equals("DENNI", StringComparison.OrdinalIgnoreCase)) return !jeNocni;
        if (povolena.Equals("NOCNI", StringComparison.OrdinalIgnoreCase)) return jeNocni;
        return true; // "OBE"
    }

    private bool MaKvalifikaci(int lekarIdx, string kvalifikace)
    {
        foreach (string k in Konfig.Lekari[lekarIdx].Kvalifikace)
        {
            if (k.Equals(kvalifikace, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private int NajdiIndexLekare(string jmeno)
    {
        for (int i = 0; i < PocetLekaru; i++)
        {
            if (Konfig.Lekari[i].Jmeno.Equals(jmeno, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private static int PrevedDenVTydnu(string text)
    {
        return text.Trim().ToLowerInvariant() switch
        {
            "po" or "pondeli" or "pondělí" => 0,
            "ut" or "út" or "utery" or "úterý" => 1,
            "st" or "streda" or "středa" => 2,
            "ct" or "čt" or "ctvrtek" or "čtvrtek" => 3,
            "pa" or "pá" or "patek" or "pátek" => 4,
            "so" or "sobota" => 5,
            "ne" or "nedele" or "neděle" => 6,
            _ => -1
        };
    }
}
