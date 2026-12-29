using NejeGravirka.Jadro.Obraz;

namespace NejeGravirka.Testy;

public class ObrazTesty
{
    [Fact]
    public void Liche_radky_se_koduji_pozpatku()
    {
        var body = new bool[20];
        body[0] = body[10] = true;
        Assert.Equal([0x80, 0x00, 0x00, 0x01], new BitmapaPaleni(10, 2, body).ZakodujHadem());
    }

    [Fact]
    public void Kodovani_a_dekodovani_vrati_stejny_motiv()
    {
        var nahoda = new Random(1);
        var b = new BitmapaPaleni(37, 23, [.. Enumerable.Range(0, 37 * 23).Select(_ => nahoda.Next(2) == 0)]);
        Assert.Equal(b.Body, BitmapaPaleni.DekodujHada(37, 23, b.ZakodujHadem()).Body);
    }

    [Fact]
    public void Doplneni_na_bajty_nezmeni_tvar_a_neprekroci_plochu()
    {
        var b = new BitmapaPaleni(3, 2, [true, false, true, false, true, true]);
        var d = b.DoplnNaBajty(490);
        Assert.Equal((8, 2), (d.Sirka, d.Vyska));
        Assert.Equal([0, 2, 9, 10], Enumerable.Range(0, 16).Where(i => d.Body[i]));
        Assert.Same(b, b.DoplnNaBajty(7));
    }

    [Theory]
    [InlineData(ZpusobPrevodu.FloydSteinberg, 0.03)]
    [InlineData(ZpusobPrevodu.Rastr, 0.07)]
    public void Dithering_zachova_prumernou_tmavost(ZpusobPrevodu zpusob, double tolerance)
    {
        foreach (byte seda in new byte[] { 32, 96, 160, 224 })
        {
            var obraz = new ObrazSedi(100, 100, [.. Enumerable.Repeat(seda, 10_000)]);
            var podil = PrevodObrazu.Preved(obraz, 100, 100, new(zpusob)).PocetBodu / 10_000.0;
            Assert.InRange(podil, 1 - seda / 255.0 - tolerance, 1 - seda / 255.0 + tolerance);
        }
    }

    [Theory]
    [InlineData(ZpusobPrevodu.Prah)]
    [InlineData(ZpusobPrevodu.FloydSteinberg)]
    [InlineData(ZpusobPrevodu.Atkinson)]
    [InlineData(ZpusobPrevodu.Rastr)]
    public void Bila_nepali_nic_a_cerna_vse(ZpusobPrevodu zpusob)
    {
        var bila = new ObrazSedi(20, 20, [.. Enumerable.Repeat((byte)255, 400)]);
        Assert.Equal(0, PrevodObrazu.Preved(bila, 20, 20, new(zpusob)).PocetBodu);
        Assert.Equal(400, PrevodObrazu.Preved(bila, 20, 20, new(zpusob, Invertovat: true)).PocetBodu);
    }

    [Fact]
    public void Zmenseni_prumeruje_plochu() =>
        Assert.Equal([128, 255], new ObrazSedi(4, 2, [0, 255, 255, 255, 255, 0, 255, 255]).ZmenVelikost(2, 1).Body);

    [Fact]
    public void Otoceni_vpravo() =>
        Assert.Equal([4, 1, 5, 2, 6, 3], new ObrazSedi(3, 2, [1, 2, 3, 4, 5, 6]).OtocVpravo().Body);

    [Fact]
    public void Draha_jede_cik_cak_a_najde_pozici()
    {
        var draha = new DrahaPaleni(new BitmapaPaleni(3, 2, [true, true, true, true, false, true]), 10);
        Assert.Equal([0, 1, 2, 5, 3], draha.Body);
        Assert.Equal(2, draha.HotovoNaPozici(1, 0));
        Assert.Equal(4, draha.HotovoNaPozici(1, 1));
        Assert.Equal(5, draha.HotovoVCase(draha.CelkemMs));
        Assert.Equal(0, draha.HotovoVCase(0));
    }
}
