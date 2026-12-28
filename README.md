# Plánovač služeb lékařů v nemocnici (C# – Windows Forms)

Jednoduchá a přehledná **okenní aplikace s tlačítky** v C# (.NET 8, Windows Forms) pro paralelní vyhledávání přípustných rozpisů 12hodinových služeb lékařů (denní a noční).

> **Poznámka:** Projekt nemá **žádné externí knihovny (NuGet balíčky)** – využívá čistě standardní knihovnu .NET 8 a Windows Forms, takže funguje i offline na libovolném školním PC s Windows a .NET 8 (nebo novějším).

## Struktura projektu

- `src/PlanovacSluzeb/` – zdrojové kódy aplikace:
  - `Modely.cs` – datové třídy pro konfiguraci, lékaře, pravidla a výsledky
  - `Logger.cs` – vláknově bezpečný logger s okamžitým zápisem na disk (`AutoFlush`)
  - `KontrolaPravidel.cs` – validace konfigurace, etická upozornění, kontrola všech pravidel a ořezávání
  - `Resic.cs` – paralelní řešič (vlákna `Thread`, fronta `ConcurrentQueue`, pauza `ManualResetEventSlim`, rušení `CancellationTokenSource`)
  - `Vystup.cs` – přehledná tabulka rozpisů pro lékaře a ukládání do souboru
  - `VykazHodin.cs` – **vlastní rozšíření (něco navíc)**: výkaz odpracovaných hodin pro mzdovou účtárnu (denní, noční, víkendy, přesčasy nad fond pracovní doby) + export do CSV pro Excel
  - `HlavniOkno.cs` – grafické okno s tlačítky a třemi záložkami (*Rozpisy služeb*, *Stav vláken*, *Výkaz hodin pro účtárnu*)
  - `Program.cs` – vstupní bod aplikace (spustí logger, řešič a otevře hlavní okno)
- `config/` – hotové konfigurace ve formátu JSON pro všech 5 ukázkových scénářů (`VO1` až `R5X`) + univerzální `sablona.json` pro rychlé zadání nových úloh
- `test/PlanovacSluzeb.Tests/` – 9 automatických testů správnosti a paralelismu
- `bin/` – spouštěcí skripty pro Windows (bez nutnosti otevírat IDE):
  - `sestavit.bat` – přeloží aplikaci do `bin/app/PlanovacSluzeb.exe`
  - `spustit.bat` – spustí samostatnou okenní aplikaci bez IDE
  - `testy.bat` – spustí sadu automatických testů
- `doc/dokumentace.md` – kompletní technická dokumentace projektu

## Rychlé spuštění bez IDE

1. Otevři složku `bin/` a dvakrát klikni na `spustit.bat` (nebo přímo na `bin/app/PlanovacSluzeb.exe`).
2. Otevře se grafické okno – aplikace po spuštění **nezačne sama počítat**, čeká na kliknutí na **▶ Start**.
3. Ovládání v okně:
   - Nahoře vybereš scénář ze seznamu nebo klikneš na **Načíst JSON...** (tlačítko **Upravit JSON** otevře soubor přímo v Poznámkovém bloku).
   - Nastavíš **Vlákna**, **Režim** (`BEZ_OMEZENI` / `LIMIT` / `TIMEOUT`), **Limit N** nebo **Timeout (s)**.
   - Ovládací tlačítka: **▶ Start**, **⏸ Pauza**, **▶ Resume**, **↻ Restart**, **⏹ Stop**, **Export výkazu (CSV)**, **Složka výstupů**, **Otevřít log**, **✖ Ukončit**.
   - V záložkách živě sleduješ **Rozpisy služeb**, **Stav vláken** (každé vlákno zvlášť) a **Výkaz hodin pro účtárnu**.

## Podrobná dokumentace

Kompletní dokumentace podle požadavků zadání je v souboru [`doc/dokumentace.md`](doc/dokumentace.md).
