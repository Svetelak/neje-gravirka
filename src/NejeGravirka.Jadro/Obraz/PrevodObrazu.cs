namespace NejeGravirka.Jadro.Obraz;

public enum ZpusobPrevodu { Prah, FloydSteinberg, Atkinson, Rastr }

/// <param name="Jas">-100 až 100, vyšší hodnota znamená méně vypálených bodů.</param>
/// <param name="Kontrast">-100 až 100</param>
/// <param name="Stiny">0 až 100, zesvětlí hlavně tmavé části</param>
/// <param name="Doostreni">0 až 100</param>
/// <param name="KrokRadku">1 = pálí se každý řádek, 2 = každý druhý…</param>
public sealed record NastaveniPrevodu(ZpusobPrevodu Zpusob, int Jas = 0, int Kontrast = 0, bool Invertovat = false,
    int Stiny = 0, int Doostreni = 0, int KrokRadku = 1);

/// <summary>Převod stupňů šedi na body, které laser vypálí nebo vynechá.</summary>
public static class PrevodObrazu
{
    private const float Stred = 127.5f;

    private static readonly (int Dx, int Dy, float Podil)[] SmesFloyd =
        [(1, 0, 7 / 16f), (-1, 1, 3 / 16f), (0, 1, 5 / 16f), (1, 1, 1 / 16f)];

    // Atkinson záměrně rozdává jen 6/8 chyby, proto má čistší světlé plochy.
    private static readonly (int Dx, int Dy, float Podil)[] SmesAtkinson =
        [(1, 0, 1 / 8f), (2, 0, 1 / 8f), (-1, 1, 1 / 8f), (0, 1, 1 / 8f), (1, 1, 1 / 8f), (0, 2, 1 / 8f)];

    private static readonly int[] Bayer4 = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    public static BitmapaPaleni Preved(ObrazSedi zdroj, int sirka, int vyska, NastaveniPrevodu nastaveni)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(nastaveni.KrokRadku, 1);
        // Rozptyl se počítá až na pálených řádcích, prosté vynechání by ho rozbilo.
        var radku = (vyska + nastaveni.KrokRadku - 1) / nastaveni.KrokRadku;
        var obraz = zdroj.ZmenVelikost(sirka, radku).Doostri(nastaveni.Doostreni);
        var hodnoty = Uprav(obraz.Body, nastaveni);
        var body = nastaveni.Zpusob switch
        {
            ZpusobPrevodu.FloydSteinberg => RozptylChyby(hodnoty, sirka, radku, SmesFloyd),
            ZpusobPrevodu.Atkinson => RozptylChyby(hodnoty, sirka, radku, SmesAtkinson),
            ZpusobPrevodu.Rastr => Rastruj(hodnoty, sirka),
            _ => Array.ConvertAll(hodnoty, h => h < Stred)
        };
        if (nastaveni.KrokRadku == 1) return new BitmapaPaleni(sirka, vyska, body);
        var ridke = new bool[sirka * vyska];
        for (var r = 0; r < radku; r++) Array.Copy(body, r * sirka, ridke, r * nastaveni.KrokRadku * sirka, sirka);
        return new BitmapaPaleni(sirka, vyska, ridke);
    }

    private static float[] Uprav(byte[] body, NastaveniPrevodu n)
    {
        // Tabulka místo výpočtu pro každý bod.
        var tabulka = new float[256];
        var k = n.Kontrast >= 0 ? 1 + n.Kontrast / 33f : 1 + n.Kontrast / 100f;
        for (var i = 0; i < 256; i++)
        {
            float h = n.Invertovat ? 255 - i : i;
            if (n.Stiny > 0) h = 255 * MathF.Pow(h / 255, 1 / (1 + n.Stiny / 50f));
            tabulka[i] = Math.Clamp((h - Stred) * k + Stred + n.Jas * 1.275f, 0, 255);
        }
        return Array.ConvertAll(body, b => tabulka[b]);
    }

    private static bool[] RozptylChyby(float[] h, int sirka, int vyska, (int Dx, int Dy, float Podil)[] smes)
    {
        var body = new bool[h.Length];
        for (var y = 0; y < vyska; y++)
            for (var x = 0; x < sirka; x++)
            {
                var i = y * sirka + x;
                body[i] = h[i] < Stred;
                var chyba = h[i] - (body[i] ? 0 : 255);
                foreach (var (dx, dy, podil) in smes)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && nx < sirka && ny < vyska) h[ny * sirka + nx] += chyba * podil;
                }
            }
        return body;
    }

    private static bool[] Rastruj(float[] h, int sirka)
    {
        var body = new bool[h.Length];
        for (var i = 0; i < h.Length; i++)
        {
            int x = i % sirka, y = i / sirka;
            body[i] = h[i] < (Bayer4[y % 4 * 4 + x % 4] + 0.5f) * 255 / 16;
        }
        return body;
    }
}
