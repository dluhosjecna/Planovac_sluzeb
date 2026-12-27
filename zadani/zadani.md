# Zadání projektu – Plánování služeb lékařů v nemocnici

Vaším úkolem je vytvořit aplikaci, doporučujeme pomocí co nejmenšího počtu řádků kódu, která bude sloužit pro plánování služeb lékařů v nemocnici. Musí využívat skutečné fyzicky paralelní zpracování ke genrování a vyhledávání rozpisů služeb lékařů. Přípustných rozpisů služeb. Služba je denní nebo noční, 12 hodinnová směna.

Aplikace musí být ale univerzálně použitelná. Musí být použitelná pro různé nemocnice. Nemocnice se mohou lišit počtem zaměstnanců, jejich kvalifikací, organizací služeb, individuálními požadavky lékařů a pravidly plánování. V závislosti na konkrétní situaci může existovat několik málo, ale také miliardy možných rozpisů a právě u těch vyšších počtů je třeba výpočetní výkon.

## Co se bude odevzdávat?

Aplikaci budete odevzdávat učiteli ve dvou kolech. Nejprve ji jako samostatný program, nikoliv jako projekt otevřený ve vývojovém prostředí, před učitelem a na školním PC spustíte. Během prvního kola nesmíte mít spuštěné žádné vývojové prostředí (PyCharm, Visual Studio, VS Code apod). Aplikaci budete spouštět, konfigurovat a ovládat stejným způsobem, jakým by s ní pracoval běžný uživatel. Ve druhém kole učitel náhodně vybere část zdrojového kódu (cca jednu obrazovku) a Vy je musíte umět vysvětlit v souvislostech, zejména proč jste je tam napsali a co by se stalo, kdyby tam nebyly. Z toho pak dostanete známku, která bude určující pro známku na vysvědčení.

## Jak takovou aplikaci vytvořit?

Musíte si položit správné otázky. Například: Jaké vstupy a konfiguraci bude aplikace potřebovat? Jaké informace budete potřebovat o nemocnici, lékařích a jejich službách? Jakým způsobem budete zadávat jednotlivá pravidla a omezení, jejich vzájemné vztahy? Podobu, způsob ovládání, datovou reprezentaci a formát vstupních a výstupních dat navrhujete Vy sami. Vstupy musí být možné zadávat **před** zahájením výpočtu, i konfigurovat například počet procesů apod. Důležitá je i konfigurace režimu aplikace. To jsou tyto tři možnosti:

| Režim | Popis |
|---|---|
| BEZ OMEZENÍ | Vyhledání všech přípustných řešení. |
| LIMIT N | Vyhledání zadaného počtu N různých přípustných řešení. Pokud jich existuje méně, vyhledání všech existujících řešení. Například prvního možného řešení a po něm výpočet zastavit |
| TIMEOUT X | Vyhledávání max po určený časový limit pak se vše ukončí, funkce timeout. |

Po spuštění aplikace automaticky nezahajujete žádné výpočty. Počkejte vždy na pokyn uživatele a po celou dobu běhu aplikace, tedy i během intenzivního výpočtu, musí mít uživatel možnost ji interaktivně ovládat. Například kdykoli musí mít možnost výpočet přerušit (pauza) a znovu obnovit. Je třeba mít připraveny minimálně následující operace nebo aktivity za běhu interaktivně:

| Akce | Požadované chování |
|---|---|
| Zapnutí generování... | Zahájí vyhledávání rozpisů podle aktuální konfigurace. |
| Zobrazení aktuálního probíhajícího stavu | Poskytne informace o aktuálním stavu výpočtu a činnosti jednotlivých výpočetních pracovníků. |
| Pozastavení generování než přijde RESUME | Pozastaví činnost výpočetních pracovníků. |
| RESUME | Obnoví pozastavený výpočet. |
| Možnost restartu | Ukončí aktuální výpočet a zahájí jej znovu od začátku. |
| Ukončení generování | Bezodkladně ukončí celou aplikaci včetně všech jejích výpočetních vláken a procesů. |
| A hlavně něco navíc | Musíte mít něco navíc, co nebylo v zadání a bude to užitečné. A nebude to mít žádný Váš spolužák, na to si dejte pozor a udržujte to v tajnosti. |

Samostatně promyslete jaké informace by měl uživatel během výpočtu vidět? Co se bude dít po jeho dokončení? Jak prezentntovat výsledky? Budou výstupy srozumitelné i lékařům? Jak se má aplikace zachovat při chybách? Nejsou některé kombinace pravidel přípustné nebo etické? Lze spustit dva programy najednou?

Aplikace musí také nějak zaznamenávat průběh své činnosti tak, aby bylo možné i po ukončení aplikace zpětně analyzovat činnost jednotlivých vláken a procesů. Zejména při poruchách, třeba kdyby se Vám uprostřed výpočtu restaroval operační systém... Způsob zaznamenávání, uchovávání a prezentace těchto informací navrhujete sami. Způsob rozdělování práce, mezivláknové a meziprocesové komunikace, synchronizace a **volba synchronizačních primitiv** jsou součástí Vašeho vlastního návrhu, a bude hlavní pro hodnocení. Dbejte na to, aby se nedělala práce dvakrát, nebo se to celé nějak nezasekávalo.

## Ukázky situací, které může aplikace řešit

Následující příklady nejsou ty, na kterých Vás budeme zkoušet. Ty budou jiné. Tyhle jsou tu proto, že podle nich sami analyzujte, jaké informace musí být aplikace schopna reprezentovat, jaké vztahy mezi nimi existují a jakým způsobem s nimi budete pracovat? (Nejedná se o úplný výčet možných pravidel ani o konkrétní testovací scénáře, musíte situaci sami analyzovat)

### VO1 - Jednoduché plánování

Na nemocničním oddělení pracují Adam a Barbora. Každý den potřebujeme obsadit jednu denní a jednu noční službu. Na každé službě musí být právě jeden lékař. Žádný lékař nesmí pracovat na obou službách během jednoho dne. Najděte všechny možnosti rozpisu služeb na pondělí a úterý a doložte, že jsou výsledky správné a úplné?

### VT2 - Individuální dostupnost lékařů

Na oddělení pracuje pět lékařů: Adam, Barbora, Cyril, David a Eva. Nemocnice potřebuje každý den obsadit jednu denní a jednu noční službu, každou jedním lékařem. Adam nemůže pracovat v pondělí a ve středu. Barbora nepracuje o víkendech. Cyril může pracovat pouze v noci. David musí mít během týdne alespoň dvě služby. Eva nesmí mít více než tři služby týdně. Žádný lékař nesmí mít více než jednu službu denně. Po noční službě nesmí následující den nastoupit na denní službu. Zjistěte, zda existuje přípustný rozpis na celý týden, a pokud ano, kolik takových rozpisů existuje?

### VU3 - Kvalifikace a vztahy mezi lékaři

Na chirurgickém oddělení pracuje osm lékařů. Adam, Barbora a Cyril mají atestaci z chirurgie. David, Eva a Filip jsou lékaři bez atestace. Gabriela má atestaci z chirurgie a intenzivní medicíny. Hana má atestaci z anesteziologie. Na každé denní i noční službě musí být přítomni dva lékaři, z nichž alespoň jeden má atestaci z chirurgie. Každý lékař smí pracovat maximálně na jedné službě denně.

David smí sloužit pouze společně s Adamem nebo Gabrielou. Barbora a Cyril nesmějí sloužit společně. Eva nemůže pracovat v úterý ani ve čtvrtek. Filip může pracovat pouze ve všední dny. Gabriela nesmí mít dvě noční služby bezprostředně po sobě. Hana může pracovat pouze během denních služeb. Najděte deset různých přípustných rozpisů na jeden týden?

### O4V - Změny v průběhu plánovaného období

Nemocnice zaměstnává deset lékařů. Potřebuje sestavit rozpis služeb na čtyři týdny. Na denní službě ve všední dny musí být tři lékaři, o víkendech postačují dva. Na noční službě musí být vždy dva lékaři.

Jden lékař, například Adam čerpá dovolenou během druhého týdne. Barbora nemůže pracovat žádné pondělí, s výjimkou posledního pondělí v měsíci. Cyril může během prvních dvou týdnů pracovat pouze ve dne, poté může pracovat i v noci. David pracuje na zkrácený úvazek a nesmí mít více než osm služeb za celé období. Eva a Filip mohou sloužit společně pouze o víkendech. Gabriela nesmí pracovat více než tři dny za sebou. Hana musí mít každý týden alespoň jednu denní službu. Ivan preferuje noční služby a Jana preferuje denní služby, ale nejde o jejich závazné požadavky. Žádný lékař nesmí pracovat na více než jedné službě denně. Najděte jeden přípustný rozpis?

### R5X - Nedostatek personálu

Na oddělení pracuje šest lékařů. Na každé denní i noční službě musí být přítomni dva lékaři. V pátek jsou tři lékaři na odborné konferenci a jeden čerpá dovolenou. Ostatní lékaři mohou pracovat maximálně na jedné službě denně. Zjistěte, zda je možné sestavit přípustný rozpis služeb na celý týden?

## Závěrem

Na odevzdávací hodině Vám zadáme slovně nebo písemně situace, obdobně jako v ukázkách uvedených v tomto zadání. Ve větách. Nedostanete tedy žádné vstupní soubory ani data ve strukturovaném formátu. Vaším úkolem bude samostatně porozumět zadání, identifikovat jednotlivé požadavky a omezení, převést je do Vámi navržené datové reprezentace a prostřednictvím uživatelského rozhraní nebo konfiguračních souborů co jste si sami připravili. V průběhu testování se mohou požadavky měnit nebo rozšiřovat, a to i během již probíhajícího výpočtu, proto je důležité mít připravené funkce výše popsané a nebo i další funkce, které si předem připravíte se budou určite hodit.

Proč použít minimální počet řádků zdrojového kódu? No vlastně nemusíte, jde o to, že musíte každému příkazu perfektně rozumět. Každému příkazu a jeho významu. Pokud se ve druhém kole zjistí, že program obsahuje cokoli, čemu nerozumíte, je práce automaticky hodnocena známkou 5 - nedostatečná. **Pozor na to. To je veliké riziko.** Do kódu se nesmí dostat nic, čemu dokonale nerozumíte.

Pravidla plánování lékařských služeb jsou pro účely tohoto projektu modelová a nemusejí odpovídat skutečným zdravotnickým nebo pracovněprávním předpisům.
