// Autor: Michael Dluhoš
// Popis: Vláknově bezpečný logger, který zapisuje okamžitě na disk (odolný proti pádu / restartu OS).

namespace PlanovacSluzeb;

public class Logger : IDisposable
{
    private readonly StreamWriter _zapisovac;
    private readonly object _zamek = new();

    public string CestaKSouboru { get; }

    public Logger(string slozkaLogu)
    {
        Directory.CreateDirectory(slozkaLogu);

        // Unikátní název podle času a ID procesu (PID) -> lze spustit více instancí programu najednou!
        string cas = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        int pid = Environment.ProcessId;
        CestaKSouboru = Path.Combine(slozkaLogu, $"beh_{cas}_PID{pid}.log");

        // AutoFlush = true zajistí, že každý řádek se ihned uloží na disk (důležité při výpadku proudu / restartu PC).
        _zapisovac = new StreamWriter(CestaKSouboru, append: true)
        {
            AutoFlush = true
        };

        Zapis("SYSTEM", $"Spuštěn logger. Soubor: {CestaKSouboru}, PID: {pid}");
    }

    public void Zapis(string zdroj, string zprava)
    {
        string radek = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{zdroj}] {zprava}";

        // lock zajistí, že dvě vlákna nikdy nezapíší do souboru současně a řádky se nepomíchají.
        lock (_zamek)
        {
            _zapisovac.WriteLine(radek);
        }
    }

    public void Dispose()
    {
        lock (_zamek)
        {
            _zapisovac.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [SYSTEM] Logger ukončen.");
            _zapisovac.Dispose();
        }
    }
}
