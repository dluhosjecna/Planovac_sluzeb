// Autor: Michael Dluhoš
// Popis: Datové modely pro konfiguraci nemocnice, lékařů, pravidel a výsledků.

using System.Text.Json.Serialization;

namespace PlanovacSluzeb;

/// <summary>
/// Režim vyhledávání rozpisů podle zadání.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RezimVyhledavani
{
    /// <summary>Najde všechny přípustné rozpisy.</summary>
    BEZ_OMEZENI,

    /// <summary>Najde maximálně N různých přípustných rozpisů.</summary>
    LIMIT,

    /// <summary>Vyhledává maximálně X sekund a pak skončí.</summary>
    TIMEOUT
}

/// <summary>
/// Hlavní konfigurace celého výpočtu načítaná ze souboru JSON.
/// </summary>
public class Konfigurace
{
    public string NazevScenare { get; set; } = "Bez názvu";
    public int PocetDnu { get; set; } = 7;

    /// <summary>
    /// První den plánování v týdnu: 0 = Po, 1 = Út, 2 = St, 3 = Čt, 4 = Pá, 5 = So, 6 = Ne.
    /// </summary>
    public int PocatecniDenVTydnu { get; set; } = 0;

    // Nastavení výpočtu a paralelismu
    public int PocetVlaken { get; set; } = Environment.ProcessorCount;
    public RezimVyhledavani Rezim { get; set; } = RezimVyhledavani.LIMIT;
    public int LimitReseni { get; set; } = 10;
    public int TimeoutSekundy { get; set; } = 30;

    /// <summary>
    /// Maximální počet rozpisů uložených do paměti/souboru (aby při milionech řešení nedošla RAM).
    /// Celkový počet nalezených řešení se ale počítá vždy přesně.
    /// </summary>
    public int MaxUlozenychReseni { get; set; } = 100;

    /// <summary>
    /// Základní týdenní fond pracovní doby v hodinách (výchozí 40 h/týden -> 160 h za 4 týdny) pro výkaz účtárny.
    /// </summary>
    public int FondHodinZaTyden { get; set; } = 40;

    public PozadavkySmen Pozadavky { get; set; } = new();
    public GlobalniPravidla Pravidla { get; set; } = new();
    public List<Lekar> Lekari { get; set; } = new();
    public VztahyLekaru Vztahy { get; set; } = new();
}

/// <summary>
/// Kolik lékařů a s jakou kvalifikací je potřeba na jednotlivých směnách.
/// </summary>
public class PozadavkySmen
{
    public int PocetLekaruDenni { get; set; } = 1;
    public int PocetLekaruNocni { get; set; } = 1;

    /// <summary>Nepovinné přepsání počtu lékařů pro víkend (So, Ne). Null = stejné jako všední den.</summary>
    public int? PocetLekaruDenniVikend { get; set; }
    public int? PocetLekaruNocniVikend { get; set; }

    /// <summary>Nepovinné přepsání počtu lékařů pro konkrétní dny (např. Den 3 potřebuje 3 lékaře).</summary>
    public List<PozadavekDne> PozadavkyDnu { get; set; } = new();

    /// <summary>Kvalifikace, které musí být na směně zastoupeny.</summary>
    public List<PozadavekKvalifikace> PozadovaneKvalifikace { get; set; } = new();
}

/// <summary>
/// Výjimka v počtu potřebných lékařů pro jeden konkrétní den (číslováno od 1).
/// </summary>
public class PozadavekDne
{
    public int Den { get; set; }
    public int? PocetLekaruDenni { get; set; }
    public int? PocetLekaruNocni { get; set; }
}

public class PozadavekKvalifikace
{
    public string Kvalifikace { get; set; } = "";
    public int MinPocet { get; set; } = 1;

    /// <summary>"OBE", "DENNI" nebo "NOCNI".</summary>
    public string Smena { get; set; } = "OBE";
}

/// <summary>
/// Globální pravidla platná pro všechny lékaře.
/// </summary>
public class GlobalniPravidla
{
    /// <summary>Maximální počet směn za jeden den (1 = lékař nesmí mít denní i noční v tentýž den).</summary>
    public int MaxSmenZaDen { get; set; } = 1;

    /// <summary>Po noční službě nesmí lékař následující den na denní službu.</summary>
    public bool ZakazDenniPoNocni { get; set; } = false;

    /// <summary>Lékař nesmí mít dvě noční služby bezprostředně po sobě.</summary>
    public bool ZakazDveNocniPoSobe { get; set; } = false;

    /// <summary>Maximální počet pracovních dnů v řadě za sebou (null = bez omezení).</summary>
    public int? MaxDnuZaSebou { get; set; }
}

/// <summary>
/// Popis jednoho lékaře a jeho individuálních požadavků.
/// </summary>
public class Lekar
{
    public string Jmeno { get; set; } = "";
    public List<string> Kvalifikace { get; set; } = new();

    /// <summary>Dny v týdnu, kdy lékař nemůže pracovat: "Po", "Ut", "St", "Ct", "Pa", "So", "Ne".</summary>
    public List<string> ZakazaneDnyVTydnu { get; set; } = new();

    /// <summary>Konkrétní čísla dnů (od 1), kdy lékař nemůže pracovat (dovolená, konference...).</summary>
    public List<int> ZakazaneDny { get; set; } = new();

    /// <summary>"OBE", "DENNI" nebo "NOCNI".</summary>
    public string PovolenaSmena { get; set; } = "OBE";

    /// <summary>Časově omezené pravidlo pro směny (např. první 2 týdny jen denní).</summary>
    public List<OmezeniSmenyObdobi> OmezeniSmenyPoDnech { get; set; } = new();

    public int? MinSmenCelkem { get; set; }
    public int? MaxSmenCelkem { get; set; }
    public int? MinSmenZaTyden { get; set; }
    public int? MaxSmenZaTyden { get; set; }
    public int? MinDennichZaTyden { get; set; }
    public int? MinNocnichZaTyden { get; set; }
    public int? MaxDnuZaSebou { get; set; }

    public bool ZakazDveNocniPoSobe { get; set; } = false;
    public bool? ZakazDenniPoNocni { get; set; }

    /// <summary>Měkká preference (nezávazná): "ZADNA", "DENNI" nebo "NOCNI".</summary>
    public string PreferovanaSmena { get; set; } = "ZADNA";

    /// <summary>Výše pracovního úvazku (1.0 = plný úvazek, 0.5 = poloviční) pro výpočet přesčasů ve výkazu hodin.</summary>
    public double Uvazek { get; set; } = 1.0;
}

public class OmezeniSmenyObdobi
{
    public int OdDne { get; set; }
    public int DoDne { get; set; }

    /// <summary>"OBE", "DENNI" nebo "NOCNI".</summary>
    public string PovolenaSmena { get; set; } = "OBE";
}

/// <summary>
/// Pravidla pro společné služby mezi více lékaři.
/// </summary>
public class VztahyLekaru
{
    /// <summary>Dvojice lékařů, kteří nesmí sloužit společně na jedné směně.</summary>
    public List<List<string>> ZakazSpolecne { get; set; } = new();

    /// <summary>Dvojice lékařů, kteří smí sloužit společně jen o víkendu (So, Ne).</summary>
    public List<List<string>> PouzeSpolecneOVikendu { get; set; } = new();

    /// <summary>Lékař smí sloužit pouze tehdy, pokud s ním slouží alespoň jeden z uvedených kolegů.</summary>
    public List<PodminkaKolegy> VyzadujeKolegu { get; set; } = new();
}

public class PodminkaKolegy
{
    public string Lekar { get; set; } = "";
    public List<string> JednohoZ { get; set; } = new();
}

/// <summary>
/// Jedno nalezené platné řešení (rozpis služeb).
/// </summary>
public class NalezenyRozpis
{
    public long CisloReseni { get; set; }
    public int CisloVlakna { get; set; }

    /// <summary>
    /// Pole směn: index 0 = Den 1 Denní, index 1 = Den 1 Noční, index 2 = Den 2 Denní...
    /// Každá položka obsahuje pole indexů lékařů přiřazených na danou směnu.
    /// </summary>
    public int[][] Smeny { get; set; } = Array.Empty<int[]>();

    public int SplnenePreference { get; set; }
}

/// <summary>
/// Informace o průběžném stavu jednoho pracovního vlákna (pro příkaz "stav").
/// </summary>
public class StavVlakna
{
    public int IdVlakna { get; set; }
    public string Stav { get; set; } = "Čeká";
    public long ZpracovaneUkoly;
    public long ProhledaneStavy;
    public long NalezeneRozpisy;
}
