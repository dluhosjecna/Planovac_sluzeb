# Jak zpracovat programátorský projekt nebo jeho část?

*Každý projekt musí mít přehlednou vnitřní strukturu a jednotná pravidla. Jejich konkrétní podoba závisí na charakteru projektu a použitých technologiích či frameworcích. Všechny vámi vytvářené části projektu však musí dodržovat stejné principy, pravidla a strukturu. Výjimkou jsou knihovny třetích stran, u nichž se tato pravidla vztahují pouze na způsob jejich použití.*

**Následující zásady jsou závazné, a to i v případě, že se liší od běžných konvencí používaného frameworku či technologie:**

- Projekt musí být převážně softwarový a mít smysluplné praktické využití.
- Projekt musí být verzován pomocí Gitu.
- U každé části projektu musí být zřejmé její autorství, a to včetně zdrojových kódů, SQL a dalších skriptů, obrázků a grafiky.
- Pokud projekt využívá databázi, musí obsahovat skripty pro její vytvoření. U relačních databází musí obsahovat DDL příkazy, případně také DML příkazy prováděné v transakcích.
- Projekt musí mít přehlednou strukturu složek, modulů či dalších komponent. Typicky `/src` pro zdrojové kódy, `/test` pro testy, `/doc` pro dokumentaci, `/bin` pro spustitelné soubory a skripty apod.
- Zdrojové kódy musí být dobře čitelné a v případě potřeby vhodně komentované.
- Projekt musí obsahovat dokumentaci, návod ke spuštění a popis použití základních funkcí, nejlépe v souboru `README.md`, HTML nebo jiném vhodném formátu.
- Projekt musí mít jasně definovaný způsob konfigurace.
- Projekt musí být spustitelný **bez použití IDE** na školním PC v učebně, kde probíhá výuka PV, nebo po dohodě s vyučujícím na jiném školním zařízení.
- Veškerý převzatý zdrojový kód musí být oddělen od vlastního kódu a umístěn v samostatné, vhodně pojmenované složce, například `/lib` nebo `/vendor`. Vlastní a převzatý kód nesmí být součástí jednoho souboru. K jejich oddělení využijte samostatné soubory, knihovny, balíčky či jiné vhodné mechanismy. Pouhé označení převzatého kódu komentářem není dostačující.
