namespace NejeGravirka.Jadro.Obraz;

/// <summary>Pořadí, v jakém laser vypaluje body, a odhad času, kdy na každý dojde.</summary>
public sealed class DrahaPaleni
{
    // Naměřeno projektem neje-rs na DK-8-KZ s firmwarem V10; pro novější KZ je to jen odhad.
    private const double PresunMs = 1.73;
    private const double NovyRadekMs = 1.0;

    private readonly int _sirka;

    public DrahaPaleni(BitmapaPaleni bitmapa, int dobaPaleniMs)
    {
        _sirka = bitmapa.Sirka;
        Body = new int[bitmapa.PocetBodu];
        CasyMs = new double[bitmapa.PocetBodu];
        var n = 0;
        double cas = 0;
        for (var y = 0; y < bitmapa.Vyska; y++)
        {
            var predchozi = -1;
            for (var i = 0; i < _sirka; i++)
            {
                var index = y * _sirka + (y % 2 == 0 ? i : _sirka - 1 - i);
                if (!bitmapa.Body[index]) continue;
                cas += (predchozi < 0 ? NovyRadekMs : (i - predchozi) * PresunMs) + dobaPaleniMs;
                predchozi = i;
                Body[n] = index;
                CasyMs[n++] = cas;
            }
        }
        CelkemMs = cas;
    }

    /// <summary>Indexy bodů (y * šířka + x) v pořadí pálení.</summary>
    public int[] Body { get; }
    public double[] CasyMs { get; }
    public double CelkemMs { get; }

    /// <summary>Kolik bodů je hotových v daném čase od začátku.</summary>
    public int HotovoVCase(double ms)
    {
        var i = Array.BinarySearch(CasyMs, ms);
        return i >= 0 ? i + 1 : ~i;
    }

    /// <summary>Kolik bodů je hotových, když je hlava na dané pozici motivu (včetně ní).</summary>
    public int HotovoNaPozici(int x, int y)
    {
        var hledany = Poradi(y * _sirka + Math.Clamp(x, 0, _sirka - 1));
        int od = 0, po = Body.Length;
        while (od < po)
        {
            var stred = (od + po) / 2;
            if (Poradi(Body[stred]) <= hledany) od = stred + 1; else po = stred;
        }
        return od;
    }

    public double CasPoBodech(int hotovo) => hotovo <= 0 || Body.Length == 0 ? 0 : CasyMs[Math.Min(hotovo, Body.Length) - 1];

    private int Poradi(int index)
    {
        int y = index / _sirka, x = index % _sirka;
        return y * _sirka + (y % 2 == 0 ? x : _sirka - 1 - x);
    }
}
