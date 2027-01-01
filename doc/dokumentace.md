# Dokumentace projektu – Plánování služeb lékařů v nemocnici

| Položka | Hodnota |
|---|---|
| **Název projektu** | Plánovač služeb lékařů v nemocnici (`PlanovacSluzeb`) |
| **Autor** | *Michael Dluhoš* |
| **Kontakt** | *dluhos@spsejecna.cz* |
| **Datum vypracování** | 1. 1. 2027 |
| **Škola** | *SPŠE Ječná* |
| **Typ projektu** | Školní projekt do předmětu PV (Programové vybavení) |
| **Verze** | 1.5 |

---

## 1. Specifikace požadavků

Cílem aplikace je univerzální, fyzicky paralelní vyhledávání přípustných rozpisů 12hodinových služeb (denní a noční) lékařů v nemocnici.

### Funkční požadavky (Use Case přehled)

```mermaid
flowchart LR
    U(["Uživatel / Plánovač"])
    U --> UC1["Vytvořit, načíst a upravit konfiguraci v okně"]
    U --> UC2["Spustit paralelní generování (BEZ_OMEZENI / LIMIT / TIMEOUT)"]
    U --> UC3["Sledovat stav vláken (Stav vláken)"]
    U --> UC4["Pozastavit a obnovit výpočet (Pauza / Resume)"]
    U --> UC5["Restartovat nebo ukončit výpočet (Restart / Stop / Ukončit)"]
    U --> UC6["Zobrazit a uložit rozpisy (Rozpisy služeb)"]
    U --> UC7["Vygenerovat výkaz hodin pro účtárnu + CSV"]
```

- Univerzální zadávání nemocnice, délky období, lékařů, kvalifikací, dostupnosti, limitů směn, výjimek pro konkrétní dny (`PozadavkyDnu`) a vztahů mezi lékaři přímo přes grafické rozhraní (tlačítka, rozbalovací seznamy a dialogy) s ukládáním/načítáním do formátu JSON – bez nutnosti měnit zdrojový kód ani ručně editovat JSON.
- Skutečné fyzické paralelní zpracování na nastavitelném počtu vláken bez duplicitní práce a bez uváznutí (deadlock).
- Podpora tří režimů vyhledávání:
  1. `BEZ_OMEZENI` – nalezení všech přípustných rozpisů.
  2. `LIMIT` – nalezení nejvýše $N$ různých přípustných rozpisů.
  3. `TIMEOUT` – vyhledávání nejdéle po dobu $X$ sekund.
- Aplikace po spuštění nezačíná výpočet automaticky; otevře grafické okno a čeká na pokyn uživatele.
- Interaktivní okenní ovládání tlačítky (Windows Forms) po celou dobu běhu: **+ Nový**, **Načíst...**, **Uložit**, **Uložit jako...**, přepínače globálních pravidel přímo v okně, kompletní správa lékařů, směn, kvalifikací, výjimek dnů a vztahů přes dialogy, **Start**, **Pauza**, **Resume**, **Restart**, **Stop**, **Export výkazu (CSV)**, **Složka výstupů**, **Otevřít log**, **Ukončit** + 5 záložek (*Rozpisy služeb*, *Lékaři*, *Nastavení oddělení*, *Stav vláken*, *Výkaz hodin pro účtárnu*).
- **Vlastní rozšíření (něco navíc) – Měsíční výkaz hodin pro účtárnu**: pro libovolný nalezený rozpis spočítá tabulku pro mzdovou účetní (celkem hodin, denní hodiny, noční hodiny, víkendové hodiny, fond pracovní doby podle úvazku a přesčasy) a uloží ji jako `.csv` pro přímé otevření v Excelu.
- Průběžné logování činnosti vláken na disk s okamžitým zápisem (`AutoFlush`) pro zpětnou analýzu i po náhlém pádu či restartu OS.
- Podpora souběžného spuštění více instancí programu (unikátní názvy logů a výstupů s ID procesu `PID`).
- Spustitelnost jako samostatný program na školním PC bez otevřeného IDE.

---

## 2. Architektura aplikace

Aplikace je navržena jednoduše a modulárně tak, aby byla přehledná a snadno udržitelná. Využívá návrhový vzor **Producer–Consumer (fronta dílčích úkolů)** pro rozdělení stromu prohledávání mezi pracovní vlákna.

### Přehled komponent (Class diagram)

```mermaid
classDiagram
    class Program {
        +Main(args)
    }
    class HlavniOkno {
        -Timer _casovac
        +SpustVypocet()
        +ObnovObrazovku()
        +ExportujVykazCsv()
    }
    class DialogyKonfigurace {
        +DialogLekar
        +DialogKvalifikace
        +DialogPozadavekDne
        +DialogDvojiceLekaru
        +DialogVyzadujeKolegu
    }
    class ParalelniResic {
        -ConcurrentQueue~Ukol~ _frontaUkolu
        -ManualResetEventSlim _pauzaEvent
        -CancellationTokenSource _cts
        +Spust(konfig)
        +Pauza()
        +Resume()
        +Zastav()
        +ZiskejStavyVlaken()
    }
    class KontrolaPravidel {
        +OverKonfiguraci(konfig)
        +OverSplnitelnost()
        +MuzeLekarNaSlot(...)
        +JeTymPlatnyProSlot(...)
        +LzeSplnitMinimaPoSlotu(...)
    }
    class Logger {
        -StreamWriter _zapisovac
        -object _zamek
        +Zapis(zdroj, zprava)
    }
    class Vystup {
        +NaformatujRozpis(...)
        +UlozVysledkyDoSouboru(...)
    }
    class VykazHodin {
        +SpocitejVykaz(...)
        +NaformatujVykaz(...)
        +UlozVykazCsv(...)
    }
    class Konfigurace {
        +NazevScenare
        +PocetDnu
        +PocetVlaken
        +Rezim
        +Lekari
        +Pravidla
        +Vztahy
    }

    Program --> HlavniOkno
    Program --> ParalelniResic
    Program --> Logger
    HlavniOkno --> ParalelniResic
    HlavniOkno --> DialogyKonfigurace
    HlavniOkno --> Konfigurace
    HlavniOkno --> Logger
    HlavniOkno --> Vystup
    HlavniOkno --> VykazHodin
    ParalelniResic --> KontrolaPravidel
    ParalelniResic --> Logger
    ParalelniResic --> Vystup
    KontrolaPravidel --> Konfigurace
```

### Rozdělení práce a volba synchronizačních primitiv

Aby nedocházelo k duplicitní práci ani k zasekávání:
1. **Rozdělení stromu (Producer)**: Před spuštěním vláken se první 1 až 3 směny rozbalí do unikátních částečných začátků rozpisu (prefixů) a vloží se do vláknově bezpečné fronty **`ConcurrentQueue<Ukol>`**. Každý úkol pokrývá jinou disjunktní větev stromu, takže dvě vlákna nikdy neprohledávají stejné řešení.
2. **Dynamické vyvažování zátěže (Consumer)**: Každé z $N$ pracovních vláken (`System.Threading.Thread`) si bere další volný úkol z fronty pomocí `TryDequeue`, dokud není fronta prázdná.
3. **Pauza a obnovení – `ManualResetEventSlim`**: Při příkazu `pauza` se zavolá `_pauzaEvent.Reset()`. Vlákna se okamžitě uspí na `_pauzaEvent.Wait(token)` a nespotřebovávají žádný výkon CPU. Příkaz `resume` zavolá `_pauzaEvent.Set()` a všechna vlákna ihned pokračují.
4. **Ukončení, limit a timeout – `CancellationTokenSource`**: Při příkazu `konec`/`stop`/`restart`, při dosažení limitu `LIMIT` nebo při vypršení `TIMEOUT` se zavolá `_cts.Cancel()`, což čistě a okamžitě ukončí všechna vlákna.
5. **Atomické čítače – `Interlocked`**: Počet nalezených řešení, zpracovaných úkolů a prohledaných stavů se aktualizuje bez zámků pomocí `Interlocked.Increment` / `Interlocked.Read`.
6. **Kritické sekce – `lock`**: Používá se pouze při ukládání nalezeného rozpisu do sdíleného seznamu (včetně přesné kontroly limitu $N$) a při zápisu řádku do logovacího souboru.

---

## 3. Popis běhu aplikace

### Stavový diagram výpočtu

```mermaid
stateDiagram-v2
    [*] --> Pripraveno : Spuštění programu
    Pripraveno --> Bezi : příkaz start
    Bezi --> Pozastaveno : příkaz pauza
    Pozastaveno --> Bezi : příkaz resume
    Bezi --> Dokonceno : Prohledáno / LIMIT / TIMEOUT
    Bezi --> Zastaveno : příkaz stop / konec
    Pozastaveno --> Zastaveno : příkaz stop / konec
    Dokonceno --> Bezi : příkaz start / restart
    Zastaveno --> Bezi : příkaz start / restart
    Dokonceno --> [*] : příkaz konec
    Zastaveno --> [*] : příkaz konec
    Pripraveno --> [*] : příkaz konec
```

### Sekvenční diagram (Start, Pauza, Resume, Konec)

```mermaid
sequenceDiagram
    actor Uzivatel
    participant Main as Program (hlavní vlákno)
    participant Resic as ParalelniResic
    participant Vlakna as Pracovní vlákna (1..N)
    participant Log as Logger (disk)

    Uzivatel->>Main: start
    Main->>Resic: Spust(konfig)
    Resic->>Resic: OverSplnitelnost() + naplnění ConcurrentQueue
    Resic->>Vlakna: Start() všech N vláken
    Resic->>Log: Zapis("Start scénáře...")
    Vlakna->>Vlakna: TryDequeue() + HledejRekurzivne()

    Uzivatel->>Main: pauza
    Main->>Resic: Pauza()
    Resic->>Vlakna: _pauzaEvent.Reset() (uspání vláken)
    Resic->>Log: Zapis("POZASTAVEN")

    Uzivatel->>Main: resume
    Main->>Resic: Resume()
    Resic->>Vlakna: _pauzaEvent.Set() (probuzení vláken)
    Resic->>Log: Zapis("OBNOVEN")

    Uzivatel->>Main: konec
    Main->>Resic: Zastav()
    Resic->>Vlakna: _cts.Cancel() + Join()
    Resic->>Log: Zapis("Ukončeno")
```

---

## 4. Rozhraní, závislosti a licence

- **Jazyk a runtime**: C# / .NET 8 Windows Forms (`net8.0-windows` se zapnutým `RollForward=Major`), spustitelné na Windows s nainstalovaným .NET 8 (nebo novějším kompatibilním běhovým prostředím).
- **Knihovny třetích stran**: **Žádné** (0 externích NuGet balíčků). Používají se výhradně vestavěné jmenné prostory .NET a Windows Forms (`System`, `System.Windows.Forms`, `System.Text.Json`, `System.Threading`, `System.Collections.Concurrent`, `System.Diagnostics`).
- **Databáze / síťová komunikace**: Aplikace nevyužívá databázi ani síťovou komunikaci.
- **Právní a licenční informace**: Projekt je vytvořen jako školní projekt pro výukové účely. Kód je autorské dílo studenta a je uvolněn pod licencí MIT (viz soubor [`LICENSE`](../LICENSE)).

---

## 5. Formát konfigurace (import) a výsledků (export)

### Import: Konfigurační soubor JSON (`config/*.json`)

| Pole | Povinné | Výchozí | Význam a přípustné hodnoty |
|---|---|---|---|
| `NazevScenare` | ne | `"Bez názvu"` | Lidsky čitelný název scénáře |
| `PocetDnu` | ano | `7` | Délka plánovacího období ve dnech (`>= 1`) |
| `PocatecniDenVTydnu` | ne | `0` | První den: `0`=Po, `1`=Út, `2`=St, `3`=Čt, `4`=Pá, `5`=So, `6`=Ne |
| `PocetVlaken` | ne | počet jader | Počet fyzických pracovních vláken (`>= 1`) |
| `Rezim` | ne | `"LIMIT"` | `"BEZ_OMEZENI"`, `"LIMIT"` nebo `"TIMEOUT"` |
| `LimitReseni` | v režimu LIMIT | `10` | Maximální počet hledaných rozpisů $N \ge 1$ |
| `TimeoutSekundy` | v režimu TIMEOUT | `30` | Časový limit v sekundách $X \ge 1$ |
| `MaxUlozenychReseni` | ne | `100` | Kolik rozpisů se uloží do RAM a výstupního souboru (chrání paměť při milionech řešení) |
| `FondHodinZaTyden` | ne | `40` | Základní týdenní fond pracovní doby v hodinách pro výpočet přesčasů ve výkazu účtárny |
| `Pozadavky.PocetLekaruDenni` | ano | `1` | Počet lékařů na denní směně ve všední dny |
| `Pozadavky.PocetLekaruNocni` | ano | `1` | Počet lékařů na noční směně |
| `Pozadavky.PocetLekaruDenniVikend` | ne | `null` | Volitelně jiný počet na denní směně o víkendu (So, Ne) |
| `Pozadavky.PozadavkyDnu` | ne | `[]` | Výjimky počtu lékařů pro konkrétní dny: `[{ "Den": 3, "PocetLekaruDenni": 3, "PocetLekaruNocni": 2 }]` |
| `Pozadavky.PozadovaneKvalifikace` | ne | `[]` | Pole objektů `{ "Kvalifikace", "MinPocet", "Smena": "OBE"|"DENNI"|"NOCNI" }` |
| `Pravidla.MaxSmenZaDen` | ne | `1` | Max. počet směn za jeden den (`1` = nesmí denní i noční v jeden den) |
| `Pravidla.ZakazDenniPoNocni` | ne | `false` | Zákaz nastoupit na denní službu ihned po včerejší noční |
| `Pravidla.ZakazDveNocniPoSobe` | ne | `false` | Zákaz dvou nočních služeb po sobě |
| `Pravidla.MaxDnuZaSebou` | ne | `null` | Maximální počet pracovních dnů v řadě |
| `Lekari[]` | ano | `[]` | Seznam lékařů: `Jmeno`, `Kvalifikace`, `ZakazaneDnyVTydnu`, `ZakazaneDny` (od 1), `PovolenaSmena`, `OmezeniSmenyPoDnech`, `MinSmenCelkem`, `MaxSmenCelkem`, `MinSmenZaTyden`, `MaxSmenZaTyden`, `MinDennichZaTyden`, `MinNocnichZaTyden`, `MaxDnuZaSebou`, `ZakazDveNocniPoSobe`, `ZakazDenniPoNocni`, `PreferovanaSmena`, `Uvazek` (výchozí `1.0`) |
| `Vztahy.ZakazSpolecne` | ne | `[]` | Dvojice jmen lékařů, kteří nesmí sloužit společně |
| `Vztahy.PouzeSpolecneOVikendu` | ne | `[]` | Dvojice jmen lékařů, kteří smí sloužit společně jen o víkendu |
| `Vztahy.VyzadujeKolegu` | ne | `[]` | `{ "Lekar": "David", "JednohoZ": ["Adam", "Gabriela"] }` |

### Export: Výsledky (`vystup/`) a Logy (`logs/`)
- **Výsledky**: Po dokončení se uloží čitelný soubor `vystup/vysledek_<scenar>_<cas>_PID<pid>.txt` s tabulkou po dnech (Denní 7:00–19:00, Noční 19:00–7:00) a souhrnem počtu směn jednotlivých lékařů.
- **Výkaz pro účtárnu (CSV)**: Záložka *Výkaz hodin pro účtárnu* a tlačítko **Export výkazu (CSV)** uloží soubor `vystup/vykaz_<scenar>_R<cislo>_<cas>_PID<pid>.csv` (oddělovač `;`, kódování UTF-8 s BOM pro český Excel) se sloupci `Lekar;Uvazek;PocetSmen;CelkemHodin;DenniHodin;NocniHodin;VikendoveHodin;FondHodin;PrescasHodin`.
- **Logy**: Zapisují se okamžitě do `logs/beh_<cas>_PID<pid>.log` ve formátu `[YYYY-MM-DD HH:mm:ss.fff] [ZDROJ] Zpráva`.

---

## 6. Instalace a spuštění bez IDE

1. Zkopíruj složku projektu na cílové PC (vyžadován .NET 8 SDK pro překlad, nebo jen .NET 8 Runtime pro spuštění již přeloženého `bin/app/PlanovacSluzeb.exe`).
2. Překlad (jednorázově): spusť `bin\sestavit.bat`.
3. Spuštění programu: spusť `bin\spustit.bat` (nebo přímo `bin\app\PlanovacSluzeb.exe`).
4. Volitelně lze jako argument předat rovnou cestu ke konfiguraci: `bin\spustit.bat config\VO1_jednoduce.json`.

---

## 7. Chybové stavy a jejich řešení

| Chybový stav | Příčina | Chování aplikace a řešení |
|---|---|---|
| Soubor nenalezen / nelze přečíst | Chybná cesta nebo poškozený soubor při načítání | Aplikace zobrazí chybový dialog a pokračuje bez pádu; uživatel vybere jiný soubor nebo založí nový scénář. |
| Neplatný formát JSON | Syntaktická chyba v ručně upraveném souboru | Zachyceno blokem `try/catch`, zalogováno do `.log` a zobrazeno uživateli. |
| Neplatné nebo rozporné hodnoty konfigurace | Např. `PocetDnu < 1`, `PocetVlaken < 1`, neznámé jméno lékaře, `MinSmenCelkem > MaxSmenCelkem`, `Uvazek <= 0` | Odhaleno v `KontrolaPravidel.OverKonfiguraci`, zobrazí přesný seznam chyb a nespustí výpočet. |
| Eticky / zdravotně riziková kombinace pravidel | Např. `MaxSmenZaDen > 1` (24 h v kuse), vypnutý `ZakazDenniPoNocni`, neomezené dny v řadě | `KontrolaPravidel.OverEtickaVarovani` zobrazí červené upozornění přímo v okně (výpočet neblokuje, protože modelové scénáře jako VO1/VU3 tyto kombinace záměrně používají). |
| Zavření okna za běhu | Uživatel klikne na **✖ Ukončit** nebo křížek okna | Zachyceno událostí `FormClosing`, čistě zastaví všechna vlákna (`_resic.Zastav()`) a zapíše ukončení do logu. |
| Nesplnitelný rozpis (např. R5X) | Nedostatek dostupných lékařů v konkrétní den nebo nesplnitelné minimum | Odhaleno v `OverSplnitelnost`, vypíše konkrétní den a důvod, vrátí 0 řešení. |
| Náhlý pád / restart OS | Výpadek napájení během výpočtu | `Logger` má `AutoFlush = true`, takže průběh všech vláken do okamžiku výpadku zůstane uložen v `logs/`. |
| Souběžné spuštění dvou instancí | Uživatel spustí program dvakrát najednou | Každá instance má v názvu logu a výstupu vlastní `PID`, soubory se nepřepisují. |

---

## 8. Ověření a testování

Automatické testy jsou v projektu `test/PlanovacSluzeb.Tests` (spuštění pomocí `bin\testy.bat`).

| Test | Scénář / ověřovaná vlastnost | Výsledek |
|---|---|---|
| Test 1 | **VO1** – přesně 4 unikátní řešení na 4 vláknech | **OK** (4 řešení, 0 duplicit) |
| Test 2 | **VT2** – přesná shoda celkového počtu řešení mezi 1 a 4 vlákny | **OK** (4 066 278 řešení: 0,59 s na 4 vláknech vs. 1,26 s na 1 vlákně) |
| Test 3 | **VU3** – režim `LIMIT` ($N=10$), kvalifikace chirurgie a vztahy mezi lékaři | **OK** (10 unikátních řešení, všechna pravidla ověřena) |
| Test 4 | **O4V** – 4 týdny, 10 lékařů, víkendy, dovolená, max 3 dny v řadě, min 1 denní/týden | **OK** (1 platný rozpis, všechny limity ověřeny) |
| Test 5 | **R5X** – nedostatek personálu v pátek | **OK** (0 řešení + přesné zdůvodnění pro Den 5) |
| Test 6 | Režim `TIMEOUT` + interaktivní `PAUZA` / `RESUME` | **OK** |
| Test 7 | Validace chybné konfigurace (0 dnů, 0 vláken, neznámý lékař) | **OK** |
| Test 8 | Výkaz hodin pro účtárnu na scénáři **O4V** (1584 h celkem, 384 h víkendy, poloviční úvazek Davida, export CSV) | **OK** |
| Test 9 | Rozporná pravidla (`Min > Max`, `Uvazek <= 0`), etická varování a výjimka `PozadavkyDnu` na `sablona.json` | **OK** |

### Zhodnocení splnění požadavků
Všechny funkční i nefunkční požadavky ze zadání jsou splněny a ověřeny:
- **Správnost a úplnost (VO1, VT2)**: Pro VO1 existují přesně 4 rozpisy ($2 \times 2 = 4$), pro VT2 bylo nalezeno přesně 4 066 278 unikátních rozpisů se 100% shodou mezi 1 a 4 vlákny (nulové duplicity i nulové ztráty).
- **Paralelismus a výkon**: Na scénáři VT2 dosahují 4 vlákna měřitelného zrychlení oproti 1 vláknu.
- **Spustitelnost bez IDE**: Aplikace má připravené spouštěcí skripty v `bin/` a zapnutý `RollForward=Major` pro běh na .NET 8 i novějších verzích na školním PC.

---

## 9. Přehled verzí a známá omezení

- **v1.0 (26. 12. 2026)**: První kompletní verze – paralelní řešič, všechny 3 režimy, interaktivní konzole, 5 ukázkových scénářů, testy, logování a dokumentace.
- **v1.1 (27. 12. 2026)**: Přidáno vlastní rozšíření – měsíční výkaz hodin pro účtárnu (`VykazHodin.cs`, příkaz `vykaz`, podpora úvazku a fondu pracovní doby, export do CSV pro Excel) a automatický test Test 8.
- **v1.2 (27. 12. 2026)**: Doplněna podpora výjimek počtu lékařů pro konkrétní dny (`PozadavkyDnu`), detekce rozporných pravidel (`Min > Max`), etická/BOZP upozornění, vláknově bezpečné čtení výsledků za běhu (`ZiskejUlozenaReseni`), chytrý `restart`, ošetření `Ctrl+C`, `sablona.json`, soubor `LICENSE`, `RollForward=Major` a Test 9.
- **v1.3 (28. 12. 2026)**: Převod uživatelského rozhraní z konzole na plnohodnotnou grafickou okenní aplikaci (Windows Forms – `HlavniOkno.cs`) s tlačítky pro běžného uživatele, živou tabulkou vláken a tabulkou mzdového výkazu hodin.
- **v1.4 (28. 12. 2026)**: Vylepšení použitelnosti pro běžného uživatele – tabulkový rozpis služeb se zvýrazněním víkendů, záložka *Lékaři a zadání*, řádek přepínačů globálních pravidel v okně + tlačítko *Uložit JSON*, automatické přenačtení upraveného JSONu při *Start*, lidská čeština v upozorněních se zalomením textu a přímé otevření vyexportovaného CSV.
- **v1.5 (1. 1. 2027)**: Kompletní grafická konfigurace bez nutnosti editovat JSON – přidány dialogy (`DialogyKonfigurace.cs`) pro přidání/úpravu/smazání lékařů, požadovaných kvalifikací, výjimek dnů a vztahů mezi lékaři, nová záložka *Nastavení oddělení* a tlačítka **+ Nový**, **Uložit** a **Uložit jako...**.
- **Známá omezení**: Při zadání velmi velkého období v režimu `BEZ_OMEZENI` může existovat astronomický počet rozpisů (miliardy), proto je pro velké úlohy vhodné použít režim `LIMIT` nebo `TIMEOUT`.
