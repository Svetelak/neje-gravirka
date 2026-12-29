# NEJE Gravírka

Aplikace pro Windows (WPF, .NET 10) k laserové gravírce NEJE KZ 10W.

- `src/NejeGravirka.Jadro` – převod obrazu, protokol, řízení, simulátor
- `src/NejeGravirka.App` – okno aplikace
- `tests/NejeGravirka.Testy` – testy, běží bez gravírky
- `docs/PROTOKOL.md` – popis protokolu a co je ověřené

Spuštění: `dotnet run --project src/NejeGravirka.App`, testy: `dotnet test`.

Aplikace je česky a anglicky, přepíná se tlačítkem **English** / **Čeština** nad plochou a volba se pamatuje. / The app has an English user interface, click **English** above the work area.

Po startu je připojený simulátor. Skutečnou gravírku vyber vpravo nahoře a klikni na **Připojit**.

**Bezpečnost:** po nahrání motivu začne laser pálit sám. Používej brýle pro 445 nm, větrej a nenechávej gravírku bez dozoru. Zastavit lze klávesou Esc, spolehlivě vypínačem na gravírce.

## Umístění materiálu

1. **Zaměřit materiál** – laser svítí na jednom bodu, který posouváš šipkami nebo kliknutím. Ukážeš buď střed tisku, nebo dva rohy materiálu; motiv se tam umístí a při dvou rozích i zmenší, když se nevejde. **Laser doprostřed** pošle laser na střed plochy, i když ještě není vybraný motiv.
2. **Živý obrys** – „Ukázat obrys“ slabě objíždí okraj motivu; motiv se dá přitom posouvat myší.
3. **Podložka s měřítkem** – jednorázově vypálená na karton připevněný v gravírce; čísla v mm odpovídají číslům na obrazovce.

Před každým pálením se obrys zapne sám a je nutné potvrdit, že sedí a stolek dojel všude. Zaměření platí, dokud se materiál nepohne nebo se gravírka nevypne.

## Testovací mřížka a materiály

Mřížka se pálí jako řada krátkých úloh (výkon platí vždy pro celou úlohu), od nejslabšího políčka. Vypálené popisky: vlevo výkon v %, nahoře doba v ms. Kliknutí na políčko převezme jeho hodnoty, které lze uložit jako materiál do `%APPDATA%\NejeGravirka\materialy.json`.


## Úprava fotky a kvalita

- **Oříznout** – na ploše myší vyber, co má zůstat; výřez zůstane na místě a ve stejném měřítku. **Vrátit ořez** obnoví celý obrázek.
- **Zesvětlit stíny** a **Doostřit** pomáhají tmavým fotkám a drobným detailům.
- **Kvalita** Normální pálí každý druhý řádek, Náhled každý třetí. Tisk je rychlejší a světlejší.
- **SVG** – cesty, základní tvary, skupiny a transformace. Text je potřeba v editoru převést na křivky, přechody se kreslí černě.

## Více motivů najednou

**Přidat motiv k tisku** odloží hotový motiv i s výkonem a dobou, potom jde vybrat další. Před pálením laser objíždí společný okraj všech motivů a pálí je jeden po druhém. Mřížka, podložka a zkouška pojezdu se skládat nedají.

## Navázání na přerušený tisk

Po zastavení nabídne aplikace **Navázat od … mm**, ručně jde řádek nastavit v kartě Pálení. Motivem ani materiálem se mezitím nesmí hnout. Po ztrátě spojení mohla gravírka pálit dál, skutečné místo je proto potřeba změřit.

## Ochrany

- Silné pálení (výkon × doba nad 600, například 70 % a 20 ms) se musí před spuštěním zvlášť potvrdit.
- Když pálení začíná méně než 3 mm od horního kraje, aplikace upozorní a nabídne posunutí.

Nastavení, rozbalené panely a historie posledních 100 tisků jsou v `%APPDATA%\NejeGravirka` (`nastaveni.json`, `historie.json`). Simulátor se do historie nezapisuje.

## Licence

MIT, viz [LICENSE](LICENSE).
