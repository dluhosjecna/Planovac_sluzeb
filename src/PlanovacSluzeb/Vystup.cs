// Autor: Michael Dluhoš
// Popis: Přehledné formátování nalezených rozpisů pro lékaře a jejich ukládání do souboru.

using System.Text;

namespace PlanovacSluzeb;

public static class Vystup
{
    /// <summary>
    /// Naformátuje jeden rozpis do přehledné tabulky srozumitelné pro lékaře i oddělení.
    /// </summary>
    public static string NaformatujRozpis(Konfigurace konfig, KontrolaPravidel pravidla, NalezenyRozpis reseni)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== Rozpis #{reseni.CisloReseni} (našlo Vlákno {reseni.CisloVlakna}, splněné preference: {reseni.SplnenePreference}) ===");
        sb.AppendLine($"{"Den",-12} | {"Denní (7:00-19:00)",-32} | {"Noční (19:00-7:00)",-32}");
        sb.AppendLine(new string('-', 82));

        var poctyLekaru = new int[konfig.Lekari.Count];

        for (int den = 0; den < konfig.PocetDnu; den++)
        {
            string denPopis = $"Den {den + 1,2} ({pravidla.NazevDne(den)})";
            int[] denni = reseni.Smeny[den * 2];
            int[] nocni = reseni.Smeny[den * 2 + 1];

            foreach (int l in denni) poctyLekaru[l]++;
            foreach (int l in nocni) poctyLekaru[l]++;

            string denniText = string.Join(", ", denni.Select(i => konfig.Lekari[i].Jmeno));
            string nocniText = string.Join(", ", nocni.Select(i => konfig.Lekari[i].Jmeno));

            sb.AppendLine($"{denPopis,-12} | {denniText,-32} | {nocniText,-32}");
        }

        sb.AppendLine(new string('-', 82));
        sb.Append("Počty směn: ");
        var souhrn = new List<string>();
        for (int i = 0; i < konfig.Lekari.Count; i++)
        {
            souhrn.Add($"{konfig.Lekari[i].Jmeno}={poctyLekaru[i]}");
        }
        sb.AppendLine(string.Join(", ", souhrn));

        return sb.ToString();
    }

    /// <summary>
    /// Uloží přehled všech uložených rozpisů do textového souboru ve složce vystup/.
    /// </summary>
    public static string UlozVysledkyDoSouboru(
        Konfigurace konfig,
        KontrolaPravidel pravidla,
        List<NalezenyRozpis> reseni,
        long celkemNalezeno,
        TimeSpan cas)
    {
        string slozka = Path.Combine(AppContext.BaseDirectory, "vystup");
        Directory.CreateDirectory(slozka);

        string bezpecnyNazev = string.Concat(konfig.NazevScenare.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
        string casStr = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        int pid = Environment.ProcessId;
        string cesta = Path.Combine(slozka, $"vysledek_{bezpecnyNazev}_{casStr}_PID{pid}.txt");

        var sb = new StringBuilder();
        sb.AppendLine($"Scénář: {konfig.NazevScenare}");
        sb.AppendLine($"Režim: {konfig.Rezim} | Vlákna: {konfig.PocetVlaken} | Čas výpočtu: {cas.TotalSeconds:F2} s");
        sb.AppendLine($"Celkem nalezeno přípustných rozpisů: {celkemNalezeno}");
        sb.AppendLine($"Zobrazeno/uloženo v tomto souboru: {reseni.Count}");
        sb.AppendLine();

        foreach (var r in reseni)
        {
            sb.AppendLine(NaformatujRozpis(konfig, pravidla, r));
        }

        File.WriteAllText(cesta, sb.ToString(), Encoding.UTF8);
        return cesta;
    }
}
