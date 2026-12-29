using NejeGravirka.Jadro.Obraz;

namespace NejeGravirka.Jadro.Zarizeni;

/// <summary>
/// Gravírka hlásí polohu asi jednou za sekundu; tady se mezi hlášeními dopočítává plynulý pohyb.
/// Když hlášení nechodí vůbec, jede se podle odhadu a <see cref="JeOdhad"/> je true.
/// </summary>
/// <param name="hotovo">Kolik bodů už je vypálených, když se navazuje na rozjetou práci.</param>
public sealed class PlynulyPrubeh(DrahaPaleni draha, double startMs, int hotovo = 0)
{
    private const double BezHlaseniMs = 3000;
    private const double MaxPredstihMs = 1500;

    private readonly double _startMs = startMs;
    private double _hlasenoCas, _hlasenoKdy, _rychlost = 1, _zobrazeno = draha.CasPoBodech(hotovo), _naposled = startMs;
    private int _pocetHlaseni;
    private double _odhadCas = draha.CasPoBodech(hotovo);

    public bool JeOdhad => _pocetHlaseni == 0 && _naposled - _startMs > BezHlaseniMs;
    public int Hotovo => draha.HotovoVCase(_zobrazeno);
    public double Podil => draha.CelkemMs <= 0 ? 1 : Math.Clamp(_zobrazeno / draha.CelkemMs, 0, 1);
    public double ZbyvaMs => Math.Max(0, draha.CelkemMs - _zobrazeno) / Math.Max(0.01, _rychlost);

    public void Hlaseni(int x, int y, double tedMs)
    {
        var cas = draha.CasPoBodech(draha.HotovoNaPozici(x, y));
        if (_pocetHlaseni > 0 && tedMs - _hlasenoKdy > 200)
        {
            var nova = Math.Max(0, cas - _hlasenoCas) / (tedMs - _hlasenoKdy);
            _rychlost = _pocetHlaseni == 1 ? nova : _rychlost * 0.6 + nova * 0.4;
        }
        (_hlasenoCas, _hlasenoKdy) = (cas, tedMs);
        _pocetHlaseni++;
    }

    public void Posun(double tedMs, bool pozastaveno)
    {
        var uplynulo = tedMs - _naposled;
        _naposled = tedMs;
        if (pozastaveno)
        {
            // Pauza se nesmí započítat do rychlosti ani do předstihu.
            _hlasenoKdy += uplynulo;
            return;
        }
        double cil;
        if (_pocetHlaseni > 0)
            cil = _hlasenoCas + _rychlost * Math.Min(MaxPredstihMs, tedMs - _hlasenoKdy);
        else
        {
            _odhadCas += uplynulo;
            cil = JeOdhad ? _odhadCas : 0;
        }
        // Na 100 % smí jen potvrzení od gravírky, viz Dokonci.
        cil = Math.Min(cil, draha.CelkemMs * 0.995);
        if (cil > _zobrazeno) _zobrazeno += (cil - _zobrazeno) * Math.Min(1, uplynulo / 150);
    }

    public void Dokonci() => _zobrazeno = draha.CelkemMs;
}
