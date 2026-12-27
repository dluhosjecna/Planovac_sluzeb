# Požadavky na dokumentaci

*Kvalitní dokumentace je nezbytnou součástí každého softwarového projektu, zejména z hlediska jeho dlouhodobé údržby a dalšího rozvoje. Projekt bez dokumentace nelze považovat za úplný, pokud k její absenci neexistuje opodstatněný důvod.*

**Při zpracování dokumentace dodržujte následující požadavky:**

- Dokumentace obsahuje **název projektu**, jméno autora, jeho kontaktní údaje, datum vypracování, název školy a informaci, že se jedná o školní projekt.
- Dokumentace obsahuje **specifikaci požadavků** uživatele či zadavatele nebo na ni odkazuje. Vhodnou formou jsou například business requirements, functional requirements nebo UML Use Case diagramy.
- Dokumentace obsahuje **popis architektury aplikace** pomocí návrhových vzorů, UML strukturálních diagramů (Class, Deployment apod.) nebo alespoň přehledového schématu zachycujícího jednotlivé komponenty a jejich vazby.
- Dokumentace obsahuje **popis běhu aplikace** v typických situacích pomocí UML behaviorálních diagramů (State, Activity, Sequence apod.). Nestačí tedy pouze statický popis komponent a jejich vazeb.
- Dokumentace obsahuje nebo odkazuje na **specifikace použitých rozhraní, protokolů a závislostí**. Vždy uvádí seznam využívaných knihoven třetích stran, jejich verzí a externích služeb, na nichž je aplikace závislá.
- Dokumentace obsahuje informace o **právních a licenčních aspektech** projektu a autorskoprávních omezeních souvisejících s jeho používáním.
- Dokumentace obsahuje popis **konfigurace** aplikace, přípustných konfiguračních hodnot a jejich významu.
- Dokumentace obsahuje postup **instalace a spuštění** aplikace a návod k použití jejích základních funkcí, případně odkazuje na soubor `README`.
- Dokumentace obsahuje popis předpokládaných **chybových stavů**, případně chybových kódů a postupů jejich řešení.
- Dokumentace obsahuje informace o **ověření, testování a validaci** aplikace, včetně popisu provedených testů, jejich výsledků a zhodnocení splnění stanovených požadavků.
- Dokumentace obsahuje **přehled verzí a známých chyb či otevřených problémů** (bugs, issues) nebo na něj odkazuje.
- **Pokud aplikace využívá databázi**, dokumentace obsahuje popis její struktury, u relační databáze E-R model včetně názvů tabulek, atributů, datových typů, klíčů a integritních omezení.
- **Pokud aplikace využívá síťovou komunikaci**, dokumentace obsahuje odpovídající síťové schéma, adresní rozsahy, používané porty a potřebnou konfiguraci.
- **Pokud aplikace využívá externí služby, hardware nebo software** (např. webový server), dokumentace obsahuje veškeré informace nezbytné pro jejich konfiguraci a provoz.
- **Pokud aplikace umožňuje import či export dat**, dokumentace obsahuje specifikaci datových formátů, povinných a nepovinných položek a pravidel importu a exportu.
- Dokumentace je zpracována **v jednom souboru ve formátu PDF nebo Markdown (.pdf, .md), případně jako HTML dokumentace** se vstupním souborem `index.htm` nebo `index.html`.
