namespace NejeGravirka.Jadro.Obraz;

/// <summary>Zdrojový obraz ve stupních šedi, 0 = černá, 255 = bílá.</summary>
public sealed class ObrazSedi
{
    public ObrazSedi(int sirka, int vyska, byte[] body)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sirka, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(vyska, 1);
        if (body.Length != sirka * vyska) throw new ArgumentException("Počet bodů neodpovídá rozměrům.", nameof(body));
        Sirka = sirka;
        Vyska = vyska;
        Body = body;
    }

    public int Sirka { get; }
    public int Vyska { get; }
    public byte[] Body { get; }

    public ObrazSedi OtocVpravo()
    {
        var cil = new byte[Body.Length];
        for (var y = 0; y < Vyska; y++)
            for (var x = 0; x < Sirka; x++)
                cil[x * Vyska + (Vyska - 1 - y)] = Body[y * Sirka + x];
        return new ObrazSedi(Vyska, Sirka, cil);
    }

    public ObrazSedi ZrcadliVodorovne()
    {
        var cil = (byte[])Body.Clone();
        for (var y = 0; y < Vyska; y++) Array.Reverse(cil, y * Sirka, Sirka);
        return new ObrazSedi(Sirka, Vyska, cil);
    }

    public ObrazSedi Vyrez(int x, int y, int sirka, int vyska)
    {
        x = Math.Clamp(x, 0, Sirka - 1);
        y = Math.Clamp(y, 0, Vyska - 1);
        sirka = Math.Clamp(sirka, 1, Sirka - x);
        vyska = Math.Clamp(vyska, 1, Vyska - y);
        var cil = new byte[sirka * vyska];
        for (var r = 0; r < vyska; r++) Array.Copy(Body, (y + r) * Sirka + x, cil, r * sirka, sirka);
        return new ObrazSedi(sirka, vyska, cil);
    }

    /// <summary>Zvýrazní hrany: přičte rozdíl proti rozmazanému okolí 3×3.</summary>
    /// <param name="sila">0–100, 0 obraz nemění</param>
    public ObrazSedi Doostri(int sila)
    {
        if (sila <= 0) return this;
        var cil = new byte[Body.Length];
        for (var y = 0; y < Vyska; y++)
            for (var x = 0; x < Sirka; x++)
            {
                int soucet = 0, pocet = 0;
                for (var sy = Math.Max(0, y - 1); sy <= Math.Min(Vyska - 1, y + 1); sy++)
                    for (var sx = Math.Max(0, x - 1); sx <= Math.Min(Sirka - 1, x + 1); sx++, pocet++)
                        soucet += Body[sy * Sirka + sx];
                double h = Body[y * Sirka + x];
                cil[y * Sirka + x] = (byte)Math.Clamp(Math.Round(h + (h - (double)soucet / pocet) * sila / 33), 0, 255);
            }
        return new ObrazSedi(Sirka, Vyska, cil);
    }

    /// <summary>Změní velikost průměrováním plochy, aby při zmenšení nezmizely tenké čáry.</summary>
    public ObrazSedi ZmenVelikost(int sirka, int vyska)
    {
        if (sirka == Sirka && vyska == Vyska) return this;
        var cil = new byte[sirka * vyska];
        double kx = (double)Sirka / sirka, ky = (double)Vyska / vyska;
        for (var y = 0; y < vyska; y++)
        {
            double y0 = y * ky, y1 = Math.Min(Vyska, y0 + ky);
            for (var x = 0; x < sirka; x++)
            {
                double x0 = x * kx, x1 = Math.Min(Sirka, x0 + kx), soucet = 0, vahy = 0;
                for (var sy = (int)y0; sy < y1; sy++)
                {
                    var vy = Math.Min(sy + 1, y1) - Math.Max(sy, y0);
                    for (var sx = (int)x0; sx < x1; sx++)
                    {
                        var v = vy * (Math.Min(sx + 1, x1) - Math.Max(sx, x0));
                        soucet += v * Body[sy * Sirka + sx];
                        vahy += v;
                    }
                }
                cil[y * sirka + x] = (byte)Math.Clamp(Math.Round(soucet / vahy), 0, 255);
            }
        }
        return new ObrazSedi(sirka, vyska, cil);
    }
}
