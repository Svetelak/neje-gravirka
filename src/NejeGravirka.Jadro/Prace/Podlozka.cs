using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Protokol;

namespace NejeGravirka.Jadro.Prace;

/// <summary>Mřížka po 5 mm přes celou plochu; na kartonu v gravírce ukazuje, kam položit materiál.</summary>
public static class Podlozka
{
    public static BitmapaPaleni Vytvor()
    {
        const int n = PrikazyKz.VelikostPlochy;
        var body = new bool[n * n];
        for (var mm = 0; mm * 1.0 / PrikazyKz.MmNaBod < n; mm += 5)
        {
            var poloha = (int)Math.Round(mm / PrikazyKz.MmNaBod);
            // Celé centimetry plnou čarou, mezi nimi tečkovaně.
            var krok = mm % 10 == 0 ? 1 : 6;
            for (var i = 0; i < n; i += krok) body[poloha * n + i] = body[i * n + poloha] = true;
            if (mm % 10 != 0) continue;
            Cislice.Napis(body, n, poloha + 6, 6, mm.ToString(), 5);
            if (mm > 0) Cislice.Napis(body, n, 6, poloha + 6, mm.ToString(), 5);
        }
        // Křížek uprostřed plochy.
        for (var i = -14; i <= 14; i++)
            for (var t = 0; t < 3; t++)
                body[(n / 2 + t) * n + n / 2 + i] = body[(n / 2 + i) * n + n / 2 + t] = true;
        return new BitmapaPaleni(n, n, body);
    }
}
