using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Protokol;

namespace NejeGravirka.Jadro.Prace;

/// <summary>Jedna úloha pro gravírku; poloha je vůči levému hornímu rohu celého motivu.</summary>
public sealed record CastPrace(BitmapaPaleni Bitmapa, int X, int Y, ParametryPaleni Parametry)
{
    public DrahaPaleni Draha { get; } = new(Bitmapa, Parametry.DobaMs);
}

/// <summary>Motiv složený z úloh, protože výkon a dobu pálení lze nastavit jen pro celou úlohu.</summary>
public sealed class PlanPrace
{
    /// <summary>Odhad času mezi úlohami: potvrzení, nahrání a přejezd hlavy.</summary>
    private const double PrechodMs = 1500;

    private readonly int[] _zacatkyBodu;
    private readonly double[] _zacatkyMs;

    public PlanPrace(int sirka, int vyska, IReadOnlyList<CastPrace> casti)
    {
        if (casti.Count == 0) throw new ArgumentException("Plán musí mít aspoň jednu část.", nameof(casti));
        Casti = casti;
        _zacatkyBodu = new int[casti.Count];
        _zacatkyMs = new double[casti.Count];
        var body = new bool[sirka * vyska];
        var poradi = new List<int>();
        double cas = 0;
        for (var i = 0; i < casti.Count; i++)
        {
            var c = casti[i];
            if (c.X < 0 || c.Y < 0 || c.X + c.Bitmapa.Sirka > sirka || c.Y + c.Bitmapa.Vyska > vyska)
                throw new ArgumentException("Část přesahuje motiv.", nameof(casti));
            if (i > 0) cas += PrechodMs;
            _zacatkyBodu[i] = poradi.Count;
            _zacatkyMs[i] = cas;
            foreach (var bod in c.Draha.Body)
            {
                var index = (c.Y + bod / c.Bitmapa.Sirka) * sirka + c.X + bod % c.Bitmapa.Sirka;
                body[index] = true;
                poradi.Add(index);
            }
            cas += c.Draha.CelkemMs;
        }
        Nahled = new BitmapaPaleni(sirka, vyska, body);
        PoradiBodu = [.. poradi];
        CelkemMs = cas;
    }

    public static PlanPrace Jednoduchy(BitmapaPaleni bitmapa, ParametryPaleni parametry) =>
        new(bitmapa.Sirka, bitmapa.Vyska, [new CastPrace(bitmapa, 0, 0, parametry)]);

    /// <summary>Jen část motivu od daného řádku, když se navazuje na přerušenou práci.</summary>
    public static PlanPrace OdRadku(BitmapaPaleni bitmapa, int radek, ParametryPaleni parametry)
    {
        if (radek <= 0) return Jednoduchy(bitmapa, parametry);
        radek = Math.Min(radek, bitmapa.Vyska - 1);
        var zbytek = new BitmapaPaleni(bitmapa.Sirka, bitmapa.Vyska - radek, bitmapa.Body[(radek * bitmapa.Sirka)..]);
        return new(bitmapa.Sirka, bitmapa.Vyska, [new CastPrace(zbytek, 0, radek, parametry)]);
    }

    public IReadOnlyList<CastPrace> Casti { get; }

    /// <summary>První pálený řádek celého motivu; null, když není co pálit.</summary>
    public int? PrvniRadek => Casti.Where(c => c.Bitmapa.PocetBodu > 0)
        .Select(c => (int?)(c.Y + Array.IndexOf(c.Bitmapa.Body, true) / c.Bitmapa.Sirka)).Min();
    public BitmapaPaleni Nahled { get; }

    /// <summary>Indexy bodů náhledu v pořadí, v jakém se vypálí.</summary>
    public int[] PoradiBodu { get; }
    public double CelkemMs { get; }

    public int BoduPred(int cast) => _zacatkyBodu[cast];
    public double MsPred(int cast) => _zacatkyMs[cast];

    /// <summary>Čas od konce dané části do konce práce.</summary>
    public double MsPo(int cast) => CelkemMs - _zacatkyMs[cast] - Casti[cast].Draha.CelkemMs;
}
