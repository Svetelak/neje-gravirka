namespace NejeGravirka.Jadro.Obraz;

/// <summary>Černobílý motiv; true = bod se vypálí.</summary>
public sealed class BitmapaPaleni
{
    public BitmapaPaleni(int sirka, int vyska, bool[] body)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sirka, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(vyska, 1);
        if (body.Length != sirka * vyska) throw new ArgumentException("Počet bodů neodpovídá rozměrům.", nameof(body));
        Sirka = sirka;
        Vyska = vyska;
        Body = body;
        PocetBodu = body.Count(b => b);
    }

    public int Sirka { get; }
    public int Vyska { get; }
    public bool[] Body { get; }
    public int PocetBodu { get; }
    public int BajtuNaRadek => (Sirka + 7) / 8;

    /// <summary>
    /// Rozšíří motiv vpravo prázdnými body na násobek 8, aby nezáleželo na tom,
    /// jak gravírka v lichých řádcích zachází s doplňkem do celého bajtu.
    /// </summary>
    public BitmapaPaleni DoplnNaBajty(int maxSirka)
    {
        var sirka = BajtuNaRadek * 8;
        if (sirka == Sirka || sirka > maxSirka) return this;
        var body = new bool[sirka * Vyska];
        for (var y = 0; y < Vyska; y++) Array.Copy(Body, y * Sirka, body, y * sirka, Sirka);
        return new BitmapaPaleni(sirka, Vyska, body);
    }

    /// <summary>
    /// Data pro gravírku: 1 = pálit, sudé řádky zleva (MSB první), liché celé pozpátku,
    /// protože hlava jezdí cik-cak.
    /// </summary>
    public byte[] ZakodujHadem()
    {
        var sirkaDat = BajtuNaRadek * 8;
        var data = new byte[BajtuNaRadek * Vyska];
        for (var y = 0; y < Vyska; y++)
            for (var x = 0; x < Sirka; x++)
            {
                if (!Body[y * Sirka + x]) continue;
                var bit = y % 2 == 0 ? x : sirkaDat - 1 - x;
                data[y * BajtuNaRadek + bit / 8] |= (byte)(0x80 >> (bit % 8));
            }
        return data;
    }

    public static BitmapaPaleni DekodujHada(int sirka, int vyska, ReadOnlySpan<byte> data)
    {
        var naRadek = (sirka + 7) / 8;
        var body = new bool[sirka * vyska];
        for (var y = 0; y < vyska; y++)
            for (var x = 0; x < sirka; x++)
            {
                var bit = y % 2 == 0 ? x : naRadek * 8 - 1 - x;
                body[y * sirka + x] = (data[y * naRadek + bit / 8] & (0x80 >> (bit % 8))) != 0;
            }
        return new BitmapaPaleni(sirka, vyska, body);
    }
}
