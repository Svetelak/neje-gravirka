# Stav projektu (28. 12. 2026)

Předávací poznámka pro pokračování. Protokol a zkušenosti z pálení jsou v `PROTOKOL.md`, popis aplikace v `../README.md`.

## Zařízení

- NEJE KZ 10W, model 20, firmware 12, plocha 490×490 bodů po 0,075 mm (36,8 mm).
- CH340 na COM5 (číslo se může změnit), ovladač WCH 3.9.2024.9 z katalogu Microsoft Update.
- Ventilátorek běží jen při pálení, při pauze stojí. To je v pořádku.
- Hlášená teplota neodpovídá laseru (v klidu stále 35, při pálení 23–26), není to ochrana před přehřátím.
- Gravírka nehlásí skutečnou polohu, jen odpočítanou. Zaseknutý stolek z dat nejde poznat.
- Firmware neměnit: přínos verze 6.0 není známý a návrat nemusí být možný.

## Aplikace

- WPF, .NET 10. Větev `feature/zaklad-aplikace` (commit jen na pokyn uživatele).
- Aktuální sestavení i s rozjezdem: `artifacts/aplikace/NejeGravirka.App.exe`. Verze v `src/NejeGravirka.App/bin/Debug` může být starší.
- 90 testů prošlo. Když aplikace běží, drží COM5 i soubory v `bin`; sestavovat pak s `-o` jinam.
- Hotovo: obrázky a text, převod na body, umístění, živý obrys, průběh, pauza a zastavení, testovací mřížka, vlastní materiály (`%APPDATA%\NejeGravirka\materialy.json`), podložka s měřítkem, simulátor.
- **Zaměření materiálu** (laser stojí na bodu → střed tisku, nebo dva rohy) a povinný obrys před pálením. Ověřeno jen v simulátoru.
- Záznam spojení s gravírkou: `%APPDATA%\NejeGravirka\komunikace.log`, předchozí v `komunikace.predchozi.log`.
- **Přidáno 28. 12. 2026, ověřeno jen v simulátoru:** navázání od řádku, souhlas se silným pálením, hlídání horního kraje, kvalita (vynechávání řádků), ořez, zesvětlení stínů, doostření, více motivů najednou, zapamatované nastavení, historie tisků, zvuk po dokončení, SVG.
- Angličtina: klíčem je český text, překlady jsou v `Preklad.Anglictina.cs`. V kódu `T("…")` a `F($"…")`, v XAML `{o:Preklad '…'}`; chybějící překlad ohlásí test.

## Ověřeno na skutečné gravírce

- Pálení, pauza, pokračování a zastavení.
- „Laser doprostřed“: laser dojede na střed, stojí a svítí (28. 12. 2026).
- Písmeno F (6×6 mm, 40 %, 10 ms) a číslo 30 (25 %, 10 ms) jsou na dřevě čitelné.
- Fotka 27,6 × 36,7 mm od horního kraje, 21 % a 5 ms: podle záznamu doběhla celá (23:35–23:48, 28. 12. 2026). Uživatel k průběhu napsal „vypada to uz dobre“; jestli se stolek hýbal po celou dobu, výslovně nepotvrdil.
- Horní část fotky na dřevě vyšla hezky (poslední známé parametry v gravírce 22 %, 5 ms).

## Otevřený problém: posuv stolku (osa Y)

1. V mřížce dvakrát chyběl vršek horní řady číslic, popisky vlevo byly v pořádku. Proto přibyl rozjezd na 1 % před každou částí; jeho účinek na dřevě není potvrzený.
2. U fotky na velkém šestiúhelníku se stolek ani ne v polovině zastavil a zbytek se vypálil do jedné čáry. Uživatel říká, že pojezdu nic nebrání, a tipuje menší skutečnou plochu.
   **Upřesnění uživatele 28. 12. 2026: pojezd byl zaseklý.** Vysvětluje to zastavení u fotky; zda i chybějící vršek mřížky, není ověřeno.
   **22:27 uživatel hlásí, že stolek při pálení fotky zase stojí.** Gravírka přitom došla jen na řádek 16 (1,2 mm za necelou minutu pálení), není tedy jisté, jestli stojí, nebo se jen pomalu posouvá. Fotka začínala u horního kraje, kde se nevejde rozjezd.
   **22:31 podložka (70 %, 20 ms) zase „jen jedna čára“**, stolek se prý jinak hýbe, jen při tisku ne. Gravírka došla na řádek 16 (1,2 mm), první řádek podložky je plná čára, takže to samo nic nedokazuje. Rozhodne tlačítko „Zkouška pojezdu“ (karta Gravírka): tři svislé čáry 15 mm (1 % uprostřed, 40 % uprostřed, 40 % od horního kraje). Podezření: slabé napájení při svitu laseru, nebo začátek u kraje bez rozjezdu.
3. Dřívější odhady příčin (před upřesněním): ztracená výchozí poloha (pomůže vypnout a zapnout), slabé napájení (má být 5 V / 2 A), nenamazaný posuv, kratší skutečná dráha, dřevo zavadí. Žádná není potvrzená.
4. Zkouška celé plochy: obrys proběhl, výsledek uživatel nesdělil. Rámeček na bílém papíru při 25 % / 5 ms nebyl vidět. Zopakován na 50 % / 10 ms, **na výsledek se čeká**.

Rámeček má 36,6 × 36,8 mm, boky čárkované, vlevo 7 rysek po 5 mm (po 10 mm delší). Zjistit: je uzavřený, kolik rysek je vidět, výška v mm, kde je tmavý flek.

## Další kroky

1. Vyhodnotit rámeček. Není-li vidět, použít šedý nebo hnědý karton, ne vyšší výkon na papír.
2. Podle výsledku omezit plochu v aplikaci, nebo vyčistit a namazat posuv a prověřit napájení.
3. Na skutečné gravírce ověřit zaměření: směr posunu šipkami, zda bod sedí s následným obrysem a zda pálení spolehlivě navazuje na obrys (jednou nenavázalo, po přidání čekání na potvrzení fotka začala pálit; příčina prvního selhání není jistá).
4. Nabídnuto, zatím neschváleno: hlídání pohybu kamerou.
5. Změna výkonu a času během pálení (posuvníky a „Použít na zbytek“): ověřit na dřevě, zda ji gravírka opravdu použije; vrácené parametry to samy nedokazují. Když ne, práci zastavit a navázat od řádku novou úlohou.
6. Vyzkoušet na odřezku navázání od řádku (sedí na sebe obě části?), dva motivy najednou a kvalitu Normální (je opravdu rychlejší?).
7. Dokončit slabou mřížku (5, 10, 20, 30 % × 5, 10, 20 ms) a uložit materiál.

## Pravidla pro práci s laserem

- Pohyb i pálení jen se souhlasem uživatele, který je u gravírky s brýlemi pro 445 nm a u vypínače.
- Nejdřív simulátor, potom skutečné zařízení. Nezkoušet neznámé příkazy ani jiné rychlosti portu.
- Pálit co nejslaběji, uživateli vadí zápach.
