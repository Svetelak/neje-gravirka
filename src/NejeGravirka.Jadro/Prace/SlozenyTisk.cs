using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Protokol;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.Jadro.Prace;

/// <summary>Motiv s pevnou polohou na ploše a vlastními hodnotami pálení.</summary>
public sealed record UmistenyMotiv(string Nazev, BitmapaPaleni Bitmapa, int X, int Y, ParametryPaleni Parametry);

/// <summary>Několik motivů vypálených za sebou, každý jako samostatná úloha.</summary>
public static class SlozenyTisk
{
    /// <returns>Plán a poloha jeho levého horního rohu na ploše.</returns>
    public static (PlanPrace Plan, int X, int Y) Sloz(IReadOnlyList<UmistenyMotiv> motivy)
    {
        // Prázdný motiv by gravírka odmítla uprostřed práce.
        var plne = motivy.Where(m => m.Bitmapa.PocetBodu > 0).ToList();
        if (plne.Count == 0) throw new ArgumentException(T("Motivy neobsahují žádný bod k vypálení."));
        int x = plne.Min(m => m.X), y = plne.Min(m => m.Y);
        var casti = plne.Select(m => new CastPrace(m.Bitmapa, m.X - x, m.Y - y, m.Parametry)).ToList();
        return (new PlanPrace(plne.Max(m => m.X + m.Bitmapa.Sirka) - x, plne.Max(m => m.Y + m.Bitmapa.Vyska) - y, casti), x, y);
    }
}
