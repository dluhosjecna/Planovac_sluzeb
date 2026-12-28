// Autor: Michael Dluhoš
// Popis: Vstupní bod okenní aplikace Windows Forms.
//        Vytvoří logger, paralelní řešič a otevře hlavní okno (výpočet nikdy nezačíná automaticky).

namespace PlanovacSluzeb;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        string slozkaLogu = Path.Combine(AppContext.BaseDirectory, "logs");
        using var logger = new Logger(slozkaLogu);
        var resic = new ParalelniResic(logger);

        string? pocatecniSoubor = (args.Length > 0 && File.Exists(args[0])) ? args[0] : null;
        Application.Run(new HlavniOkno(logger, resic, pocatecniSoubor));
    }
}
