// Autor: Michael Dluhoš
// Popis: Vlastní rozšíření (něco navíc) – výkaz odpracovaných hodin pro mzdovou účtárnu.
//        Pro vybraný rozpis spočítá celkové hodiny, denní/noční hodiny, víkendové hodiny
//        a přesčasy nad fond pracovní doby + umí výkaz exportovat do CSV pro Excel.

using System.Text;

namespace PlanovacSluzeb;

/// <summary>
/// Jeden řádek mzdového výkazu = souhrn hodin jednoho lékaře.
/// </summary>
public class RadekVykazu
{
    public string Jmeno { get; set; } = "";
    public double Uvazek { get; set; } = 1.0;
    public int PocetSmen { get; set; }
    public int DenniHodin { get; set; }
    public int NocniHodin { get; set; }
    public int VikendoveHodin { get; set; }
    public int CelkemHodin { get; set; }
    public int FondHodin { get; set; }
    public int PrescasHodin { get; set; }
}

public static class VykazHodin
{
    public const int DelkaSmenyHodin = 12;

    /// <summary>
    /// Spočítá mzdový výkaz hodin pro všechny lékaře z jednoho nalezeného rozpisu.
    /// </summary>
    public static List<RadekVykazu> SpocitejVykaz(Konfigurace konfig, KontrolaPravidel pravidla, NalezenyRozpis reseni)
    {
        var radky = new List<RadekVykazu>();

        // Vytvoříme prázdný řádek výkazu pro každého lékaře a spočítáme jeho fond pracovní doby
        for (int i = 0; i < konfig.Lekari.Count; i++)
        {
            var lekar = konfig.Lekari[i];
            int fond = (int)Math.Round(konfig.FondHodinZaTyden * (konfig.PocetDnu / 7.0) * lekar.Uvazek);

            radky.Add(new RadekVykazu
            {
                Jmeno = lekar.Jmeno,
                Uvazek = lekar.Uvazek,
                FondHodin = fond
            });
        }

        // Projdeme všechny dny a směny rozpisu a přičteme každému lékaři 12 hodin za odslouženou směnu
        for (int den = 0; den < konfig.PocetDnu; den++)
        {
            bool jeVikend = pravidla.JeVikend(den);
            int[] denni = reseni.Smeny[den * 2];
            int[] nocni = reseni.Smeny[den * 2 + 1];

            foreach (int lekarIdx in denni)
            {
                var r = radky[lekarIdx];
                r.PocetSmen++;
                r.DenniHodin += DelkaSmenyHodin;
                r.CelkemHodin += DelkaSmenyHodin;
                if (jeVikend) r.VikendoveHodin += DelkaSmenyHodin;
            }

            foreach (int lekarIdx in nocni)
            {
                var r = radky[lekarIdx];
                r.PocetSmen++;
                r.NocniHodin += DelkaSmenyHodin;
                r.CelkemHodin += DelkaSmenyHodin;
                if (jeVikend) r.VikendoveHodin += DelkaSmenyHodin;
            }
        }

        // Spočítáme přesčasy (vše nad fond pracovní doby daného lékaře)
        foreach (var r in radky)
        {
            r.PrescasHodin = Math.Max(0, r.CelkemHodin - r.FondHodin);
        }

        return radky;
    }

    /// <summary>
    /// Naformátuje výkaz hodin do přehledné textové tabulky pro mzdovou účtárnu.
    /// </summary>
    public static string NaformatujVykaz(Konfigurace konfig, KontrolaPravidel pravidla, NalezenyRozpis reseni)
    {
        var radky = SpocitejVykaz(konfig, pravidla, reseni);
        var sb = new StringBuilder();

        sb.AppendLine($"=== VÝKAZ HODIN PRO ÚČTÁRNU – {konfig.NazevScenare} (Rozpis #{reseni.CisloReseni}) ===");
        sb.AppendLine($"Období: {konfig.PocetDnu} dnů | Základní fond: {konfig.FondHodinZaTyden} h/týden | Směna: {DelkaSmenyHodin} h");
        sb.AppendLine(new string('-', 94));
        sb.AppendLine(
            $"{"Lékař",-14} | {"Úvazek",6} | {"Směn",4} | {"Celkem h",8} | {"Denní h",7} | {"Noční h",7} | {"Víkend h",8} | {"Fond h",6} | {"Přesčas h",9}");
        sb.AppendLine(new string('-', 94));

        int sumSmen = 0, sumCelkem = 0, sumDenni = 0, sumNocni = 0, sumVikend = 0, sumFond = 0, sumPrescas = 0;

        foreach (var r in radky)
        {
            sb.AppendLine(
                $"{r.Jmeno,-14} | {r.Uvazek,6:0.0} | {r.PocetSmen,4} | {r.CelkemHodin,8} | {r.DenniHodin,7} | {r.NocniHodin,7} | {r.VikendoveHodin,8} | {r.FondHodin,6} | {r.PrescasHodin,9}");

            sumSmen += r.PocetSmen;
            sumCelkem += r.CelkemHodin;
            sumDenni += r.DenniHodin;
            sumNocni += r.NocniHodin;
            sumVikend += r.VikendoveHodin;
            sumFond += r.FondHodin;
            sumPrescas += r.PrescasHodin;
        }

        sb.AppendLine(new string('-', 94));
        sb.AppendLine(
            $"{"CELKEM",-14} | {"",6} | {sumSmen,4} | {sumCelkem,8} | {sumDenni,7} | {sumNocni,7} | {sumVikend,8} | {sumFond,6} | {sumPrescas,9}");

        return sb.ToString();
    }

    /// <summary>
    /// Uloží mzdový výkaz jako soubor CSV (oddělovač středník + UTF-8 BOM pro přímé otevření v českém Excelu).
    /// </summary>
    public static string UlozVykazCsv(Konfigurace konfig, KontrolaPravidel pravidla, NalezenyRozpis reseni)
    {
        var radky = SpocitejVykaz(konfig, pravidla, reseni);

        string slozka = Path.Combine(AppContext.BaseDirectory, "vystup");
        Directory.CreateDirectory(slozka);

        string bezpecnyNazev = string.Concat(konfig.NazevScenare.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
        string casStr = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        int pid = Environment.ProcessId;
        string cesta = Path.Combine(slozka, $"vykaz_{bezpecnyNazev}_R{reseni.CisloReseni}_{casStr}_PID{pid}.csv");

        var sb = new StringBuilder();
        sb.AppendLine("Lekar;Uvazek;PocetSmen;CelkemHodin;DenniHodin;NocniHodin;VikendoveHodin;FondHodin;PrescasHodin");

        foreach (var r in radky)
        {
            sb.AppendLine($"{r.Jmeno};{r.Uvazek:0.0};{r.PocetSmen};{r.CelkemHodin};{r.DenniHodin};{r.NocniHodin};{r.VikendoveHodin};{r.FondHodin};{r.PrescasHodin}");
        }

        // UTF8Encoding(encoderShouldEmitUTF8Identifier: true) zapíše BOM, aby Excel správně zobrazil českou diakritiku
        File.WriteAllText(cesta, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        return cesta;
    }
}
