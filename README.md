# Plánovač služeb lékařů v nemocnici (C#)

Jednoduchá a přehledná konzolová aplikace v C# (.NET 8) pro paralelní vyhledávání přípustných rozpisů 12hodinových služeb lékařů (denní a noční).

> **Poznámka:** Projekt nemá **žádné externí knihovny (NuGet balíčky)** – využívá čistě standardní knihovnu .NET 8, takže funguje i offline na libovolném školním PC s nainstalovaným .NET.

## Struktura projektu

- `src/PlanovacSluzeb/` – zdrojové kódy aplikace:
  - `Modely.cs` – datové třídy pro konfiguraci, lékaře, pravidla a výsledky
  - `Logger.cs` – vláknově bezpečný logger s okamžitým zápisem na disk (`AutoFlush`)
  - `KontrolaPravidel.cs` – validace konfigurace, kontrola všech pravidel a ořezávání
  - `Resic.cs` – paralelní řešič (vlákna `Thread`, fronta `ConcurrentQueue`, pauza `ManualResetEventSlim`, rušení `CancellationTokenSource`)
  - `Vystup.cs` – přehledná tabulka rozpisů pro lékaře a ukládání do souboru
  - `VykazHodin.cs` – **vlastní rozšíření (něco navíc)**: výkaz odpracovaných hodin pro mzdovou účtárnu (denní, noční, víkendy, přesčasy nad fond pracovní doby) + export do CSV pro Excel
  - `Program.cs` – interaktivní konzolové ovládání
- `config/` – hotové konfigurace ve formátu JSON pro všech 5 ukázkových scénářů (`VO1` až `R5X`) + univerzální `sablona.json` pro rychlé zadání nových úloh
- `test/PlanovacSluzeb.Tests/` – automatické testy správnosti a paralelismu
- `bin/` – spouštěcí skripty pro Windows (bez nutnosti otevírat IDE):
  - `sestavit.bat` – přeloží aplikaci do `bin/app/PlanovacSluzeb.exe`
  - `spustit.bat` – spustí samostatnou aplikaci bez IDE
  - `testy.bat` – spustí sadu automatických testů
- `doc/dokumentace.md` – kompletní technická dokumentace projektu

## Rychlé spuštění bez IDE

1. Otevři složku `bin/` a spusť `spustit.bat` (případně z příkazového řádku `bin\spustit.bat`).
2. Aplikace po spuštění **nezačne sama počítat**, čeká na tvůj příkaz.
3. Základní příkazy v aplikaci:
   - `nacist` – vybereš konfigurační soubor ze složky `config/` (nebo zadáš `nacist config\VO1_jednoduce.json`)
   - `nastaveni` – můžeš změnit počet vláken a režim (`BEZ_OMEZENI`, `LIMIT`, `TIMEOUT`)
   - `start` – spustí paralelní generování rozpisů
   - `stav` – zobrazí aktuální průběh a stav jednotlivých pracovních vláken
   - `pauza` / `resume` – pozastaví a znovu obnoví výpočet
   - `restart` – zastaví aktuální výpočet, znovu načte konfiguraci a spustí od začátku
   - `vysledky [N]` – vypíše prvních `N` nalezených rozpisů v přehledné tabulce
   - `vykaz [cislo]` – zobrazí mzdový výkaz hodin pro účtárnu a uloží ho do `.csv` pro Excel (výchozí rozpis `#1`)
   - `konec` – ihned ukončí všechna vlákna a celou aplikaci

## Podrobná dokumentace

Kompletní dokumentace podle požadavků zadání je v souboru [`doc/dokumentace.md`](doc/dokumentace.md).
