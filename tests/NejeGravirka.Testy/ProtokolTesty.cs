using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Protokol;

namespace NejeGravirka.Testy;

public class ProtokolTesty
{
    // Skutečná odpověď gravírky NEJE KZ 10W na identifikaci (28. 12. 2026).
    private static readonly byte[] SkutecnaOdpoved = Convert.FromHexString((
        "FF-02-14-01-FF-AA-23-01-01-14-01-0C-01-EA-01-EA-00-00-00-00-4B-4B-00-00-BE-00-00-01-C2-00-59-4E-4E-59-59-4E-59-4E-55-" +
        "FF-AA-0B-03-01-06-33-02-00-00-55-FF-AA-10-02-01-01-00-00-64-00-B4-01-21-00-82-55-FF-AA-0B-0B-02-23-FF-FF-FF-00-55").Replace("-", ""));

    private static readonly ZpravaKz[] OcekavaneZpravy =
    [
        new InfoZarizeni(20, 12, 490, 490, 75, 115200, true, true),
        new PlatneParametry(6, 51, 2),
        new StavZarizeni(0),
        new Telemetrie(35)
    ];

    [Fact]
    public void Precte_skutecnou_odpoved_gravirky() =>
        Assert.Equal(OcekavaneZpravy, new ParserRamcu().Pridej(SkutecnaOdpoved).Select(ZpravaKz.Precti));

    [Fact]
    public void Parser_slozi_ramce_po_jednom_bajtu()
    {
        var parser = new ParserRamcu();
        Assert.Equal(OcekavaneZpravy, SkutecnaOdpoved.SelectMany(b => parser.Pridej([b])).Select(ZpravaKz.Precti));
    }

    // Zachyceno při skutečném pálení motivu 80×80 bodů.
    [Fact]
    public void Precte_skutecny_prubeh_a_dokonceni()
    {
        var data = Convert.FromHexString("FFAA0B0B021AFFFFFF0055FFAA0E0D02254C0014004E003E55FFAA080C01010055");
        Assert.Equal([new Telemetrie(26), new PrubehPaleni(76, 20, 78, 62), new UdalostZarizeni(1)],
            new ParserRamcu().Pridej(data).Select(ZpravaKz.Precti));
    }

    [Fact]
    public void Hlavicka_odpovida_programu_pro_KZ3000()
    {
        var hlavicka = PrikazyKz.HlavickaUlohy(235, 235, new BitmapaPaleni(16, 16, new bool[256]));
        Assert.Equal("FFAA16040201" + "50" + "00EB00EB00100010" + "00000020" + "0010" + "55", Convert.ToHexString(hlavicka));
    }

    [Fact]
    public void Hlavicka_zaokrouhli_sirku_dat_na_bajty()
    {
        var h = PrikazyKz.HlavickaUlohy(0, 0, new BitmapaPaleni(490, 490, new bool[490 * 490]));
        Assert.Equal("01F001EA" + "000076AC" + "01EA", Convert.ToHexString(h, 11, 10));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(481, 0)]
    [InlineData(0, 481)]
    public void Motiv_mimo_plochu_se_odmitne(int x, int y) =>
        Assert.Throws<ArgumentException>(() => PrikazyKz.HlavickaUlohy(x, y, new BitmapaPaleni(10, 10, new bool[100])));

    [Theory]
    [InlineData(0, 50)]
    [InlineData(101, 50)]
    [InlineData(10, 0)]
    [InlineData(10, 101)]
    public void Parametry_mimo_rozsah_se_odmitnou(int doba, int vykon) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PrikazyKz.Parametry(new ParametryPaleni(doba, vykon)));
}
