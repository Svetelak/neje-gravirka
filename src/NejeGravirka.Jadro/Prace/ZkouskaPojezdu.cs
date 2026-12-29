using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Protokol;

namespace NejeGravirka.Jadro.Prace;

/// <summary>
/// Tři svislé čáry 15 mm, při kterých stolek jede rychle a je na něm vidět, jestli se při tisku hýbe:
/// 1. neviditelná na 1 %, 2. pálená se stejným začátkem, 3. pálená od horního kraje, kde se nevejde rozjezd.
/// Stojí-li stolek jen při pálených, chybí nejspíš napájení; jen při třetí, vadí začátek u kraje.
/// </summary>
public static class ZkouskaPojezdu
{
    private const int Delka = 200;
    private const int Tloustka = 3;
    private const int Zacatek = 150;
    private const int Rozestup = 80;

    private static readonly ParametryPaleni Neviditelne = new(1, 1);
    private static readonly ParametryPaleni Viditelne = new(10, 40);

    public static PlanPrace Vytvor()
    {
        var cara = new BitmapaPaleni(Tloustka, Delka, [.. Enumerable.Repeat(true, Tloustka * Delka)]);
        return new(2 * Rozestup + Tloustka, Zacatek + Delka,
        [
            new(cara, 2 * Rozestup, Zacatek, Neviditelne),
            new(cara, Rozestup, Zacatek, Viditelne),
            new(cara, 0, 0, Viditelne)
        ]);
    }
}
