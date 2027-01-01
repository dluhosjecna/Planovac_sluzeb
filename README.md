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
  - `HlavniOkno.cs` – grafické okno s tlačítky, přepínači pravidel a pěti záložkami (*Rozpisy služeb*, *Lékaři*, *Nastavení oddělení*, *Stav vláken*, *Výkaz hodin pro účtárnu*)
  - `DialogyKonfigurace.cs` – jednoduché dialogy pro přidání/úpravu lékaře, kvalifikací, výjimek dnů a vztahů mezi lékaři bez editace JSONu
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
3. Ovládání v okně (vše bez ruční editace JSONu):
   - Nahoře vybereš hotový scénář ze seznamu, nebo klikneš na **+ Nový** (vytvoří čistý scénář), **Načíst...**, **Uložit** či **Uložit jako...**.
   - Nastavíš **Vlákna**, **Režim** (`BEZ OMEZENÍ` / `LIMIT N` / `TIMEOUT X`), **Limit N**, **Timeout (s)** i přepínače v řádku **Pravidla** (*Zákaz denní po noční*, *Zákaz 2 nočních po sobě*, *Max směn/den*, *Max dnů v řadě*, *Fond hodin*).
   - V záložce **Lékaři** přidáváš, upravuješ (tlačítkem i dvojklikem) a mažeš jednotlivé lékaře včetně jejich kvalifikací, úvazku, povolené směny, dovolených a limitů.
   - V záložce **Nastavení oddělení** nastavuješ název scénáře, počet dnů, počáteční den v týdnu, počty lékařů na směnách (včetně víkendů a výjimek pro konkrétní dny), požadované kvalifikace i vztahy mezi lékaři.
   - Ovládací tlačítka: **▶ Start**, **⏸ Pauza**, **▶ Resume**, **↻ Restart**, **⏹ Stop**, **Export výkazu (CSV)** (s dotazem na přímé otevření v Excelu), **Složka výstupů**, **Otevřít log**, **✖ Ukončit**.
   - V záložkách živě sleduješ **Rozpisy služeb**, **Lékaři**, **Nastavení oddělení**, **Stav vláken** a **Výkaz hodin pro účtárnu**.

## Podrobná dokumentace

Kompletní dokumentace podle požadavků zadání je v souboru [`doc/dokumentace.md`](doc/dokumentace.md).
