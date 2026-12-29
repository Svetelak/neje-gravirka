# Protokol gravírky NEJE KZ 10W

Model 20, firmware 12. Ověřeno na skutečném kusu 28. 12. 2026 vypálením motivu 80×80 bodů (40 %, 10 ms).

**Port:** CH340 (`1A86:7523`), 57600 8N1, DTR i RTS zapnuté. Ovladač ruší asynchronní čtení (chyba 995), port se proto čte dotazováním.

## Příkazy

| Účel | Bajty | Ověřeno |
|---|---|---|
| Navázání | `FF 09 5A A5` → `FF 02 14 01` | ano |
| Identifikace | `FF AA 08 01 01 5A A5 55` | ano |
| Parametry | `FF AA 0B 03 01 <ms> <%> <ukazovátko> 00 00 55`, gravírka je vrátí zpět | ano |
| Obrys | `FF AA 10 05 01 50 02 <x> <y> <š> <v> 55`, bez odpovědi | odesláno, pohyb potvrdí uživatel |
| Najet na bod | `FF AA 10 05 01 50 01 <x> <y> FF FF FF FF 55`, bez odpovědi | ano, laser dojede, stojí a svítí (potvrdil uživatel) |
| Konec obrysu | totéž s nulami od 7. bajtu | odesláno |
| Úloha | `FF AA 16 04 02 01 50 <x> <y> <š8> <v> <bajtů, 4 B> <š> 55` + data | ano |
| Pauza / pokračovat / zastavit | `FF AA 08 02 01 01 <00 / 01 / 02> 55`, odpoví stavem `02` / `50` / `00` | ano |

Čísla jsou big-endian, `š8` je šířka zaokrouhlená na násobek 8. **Po přijetí dat začne laser pálit sám.**
Data: 1 = pálit; sudé řádky zleva (MSB první), liché celé pozpátku. Rozměr a poloha se vejdou do 490×490 bodů po 0,075 mm.

## Zprávy při práci

| Bajty | Význam |
|---|---|
| `FF AA 08 04 01 02 01 55` | úloha přijata |
| `FF AA 08 04 01 03 <%> 55` | průběh příjmu |
| `FF AA 08 04 01 04 01 55` | příjem dokončen |
| `FF AA 0E 0D 02 25 <%> <s> <x> <y> 55` | průběh asi 1× za sekundu, poloha vůči rohu motivu |
| `FF AA 08 0C 01 01 00 55` | dokončeno |
| `FF AA 10 02 01 01 <stav> <x> <y> <š8> <v> 55` | stav: 00 v klidu, 02 pozastaveno, 50 pracuje |
| `FF AA 0B 0B 02 <°C> FF FF FF 00 55` | telemetrie 1× za sekundu; při pálení hlásila 23–27, v klidu 35, význam hodnoty tedy není jistý |

## Zdroje

- program HomoFaciens pro KZ3000 (`engrave.c`) – hlavička úlohy a data
- `pavelprokes/neje-2-mini-web-engraver` – význam zpráv příbuzné NEJE 2 Mini
- `mfeinb/NEJE-revival` má v hlavičce úlohy pro KZ chybu (chybí bajt `50`), nepoužívat

## Zkušenosti z pálení

- Číslice vysoké 1,6 mm s čarou 0,2 mm byly při 60 % a 15 ms na dřevě nečitelné. Výška 2,6 mm s čarou 0,4 mm je při 25 % a 10 ms čitelná.
- Na začátku úlohy se první řádky vypálí přes sebe, stolek se rozjede se zpožděním. V mřížce chyběl vršek horní řady číslic (dvakrát), pozdější popisky vlevo byly v pořádku. U zkoušky poblíž středu plochy se to neprojevilo.
- Před každou částí se proto provede rozjezd: 8 × nejvýš 40 bodů na 1 % a 1 ms těsně nad motivem. Účinek v mřížce zatím není na dřevě ověřený. Méně než 4 body od horního okraje se na rozjezd nevejde.
- Obrys 8×8 bodů nejde použít jako ukazovátko, laser při něm skáče (zkusil uživatel).
- Fotka spuštěná hned po velkém obrysu se nevypálila: gravírka nic nehlásila a teplota zůstala na 35. Aplikace proto po obrysu opakuje parametry, dokud je gravírka nevrátí, a data pošle až po přijetí úlohy (`04 01 02`). Další pokus už pálil, gravírka parametry vrátila hned napoprvé, příčina selhání tedy není jistá.
- Šířka dat se doplňuje na násobek 8 preventivně, vliv na výsledek není ověřený.
