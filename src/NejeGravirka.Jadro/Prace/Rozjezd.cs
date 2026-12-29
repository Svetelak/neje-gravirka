using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Protokol;

namespace NejeGravirka.Jadro.Prace;

/// <summary>
/// Krátká úloha na 1 % výkonu těsně nad motivem. Bez ní se na začátku pálení stolek ještě nehýbe
/// a první řádky se vypálí přes sebe (na dřevě chyběl vršek číslic).
/// </summary>
public static class Rozjezd
{
    /// <summary>Kolik řádků nad motivem je potřeba na celý rozjezd.</summary>
    public const int Vyska = 40;
    private const int MinVyska = 4;
    private const int Sirka = 8;

    /// <returns>Úloha s absolutní polohou, nebo null, když nad motivem není místo.</returns>
    public static CastPrace? Pro(CastPrace cast, int x, int y)
    {
        var prvni = Array.IndexOf(cast.Bitmapa.Body, true);
        if (prvni < 0) return null;
        var prvniRadek = y + cast.Y + prvni / cast.Bitmapa.Sirka;
        var vyska = Math.Min(Vyska, prvniRadek);
        if (vyska < MinVyska) return null;
        var sloupec = Math.Min(x + cast.X + prvni % cast.Bitmapa.Sirka, PrikazyKz.VelikostPlochy - Sirka);
        var body = Enumerable.Repeat(true, Sirka * vyska).ToArray();
        return new CastPrace(new BitmapaPaleni(Sirka, vyska, body), sloupec, prvniRadek - vyska, new(1, 1));
    }
}
