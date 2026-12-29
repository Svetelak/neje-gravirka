using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Prace;
using NejeGravirka.Jadro.Protokol;
using NejeGravirka.Jadro.Zarizeni;

namespace NejeGravirka.Testy;

public class ZamereniTesty
{
    [Fact]
    public void Stred_motivu_padne_na_stred_znacky()
    {
        var z = Zamereni.NaStred(Zamereni.Znacka(200, 100));
        Assert.Equal((150, 80, true), z.Umisti(100, 40));
    }

    [Fact]
    public void Motiv_u_kraje_se_posune_na_plochu_a_ohlasi_to()
    {
        var z = Zamereni.NaStred(Zamereni.Znacka(0, 489));
        Assert.Equal((0, 390, false), z.Umisti(100, 100));
    }

    [Theory]
    [InlineData(-5, 1000, 0, 489)]
    [InlineData(489, 0, 489, 0)]
    public void Znacka_zustane_na_plose(int x, int y, int cekaneX, int cekaneY)
    {
        var z = Zamereni.Znacka(x, y);
        Assert.Equal((cekaneX, cekaneY), (z.X, z.Y));
        PrikazyKz.Bod(z.X, z.Y); // nesmí vyhodit výjimku
    }

    [Fact]
    public void Rohy_urci_material()
    {
        var z = Zamereni.ZRohu(Zamereni.Znacka(100, 50), Zamereni.Znacka(299, 149));
        Assert.Equal(new Vymera(100, 50, 200, 100), z.Oblast);
        Assert.Equal((150, 80, true), z.Umisti(100, 40));
    }

    [Fact]
    public void Rohy_v_krajich_plochy_daji_celou_plochu() =>
        Assert.Equal(new Vymera(0, 0, 490, 490), Zamereni.ZRohu(Zamereni.Znacka(0, 0), Zamereni.Znacka(999, 999)).Oblast);

    [Theory]
    [InlineData(100, 200)]
    [InlineData(50, 200)]
    [InlineData(200, 90)]
    public void Prohozene_rohy_se_odmitnou(int x, int y) =>
        Assert.Throws<ArgumentException>(() => Zamereni.ZRohu(Zamereni.Znacka(100, 100), Zamereni.Znacka(x, y)));

    [Theory]
    [InlineData(300, 1.0, 100)] // omezí výška
    [InlineData(300, 0.1, 200)] // omezí šířka
    [InlineData(60, 1.0, 60)]   // menší motiv se nezvětší
    public void Motiv_se_zmensi_do_materialu(int sirka, double pomer, int cekana) =>
        Assert.Equal(cekana, Zamereni.ZRohu(Zamereni.Znacka(100, 50), Zamereni.Znacka(299, 149)).OmezSirku(sirka, pomer));

    [Fact]
    public void Motiv_vetsi_nez_material_neni_presne() =>
        Assert.False(Zamereni.ZRohu(Zamereni.Znacka(100, 100), Zamereni.Znacka(149, 149)).Umisti(80, 80).Presne);

    [Fact]
    public void Prikaz_na_bod_ma_spravne_bajty() =>
        Assert.Equal(Convert.FromHexString("FFAA100501500100F501E9FFFFFFFF55"), PrikazyKz.Bod(245, 489));

    [Fact]
    public async Task Laser_stoji_na_bodu_a_obrys_ho_vystrida()
    {
        var sim = new SimulatorKz();
        var klient = new GravirkaKlient(sim);
        await klient.PripojAsync();
        await klient.ZapniObrysAsync(10, 10, 20, 20);

        // Druhý přesun přijde během čekání na konec obrysu a musí platit jako poslední.
        await Task.WhenAll(klient.UkazBodAsync(245, 245), klient.UkazBodAsync(100, 50));
        Assert.Equal((100, 50), sim.Bod);
        Assert.False(sim.ObrysBezi);

        await klient.ZapniObrysAsync(10, 10, 20, 20);
        Assert.Null(sim.Bod);
        Assert.True(sim.ObrysBezi);
    }

    [Fact]
    public async Task Paleni_nejdriv_ukonci_obrys_a_zastaveni_pri_tom_zabere()
    {
        var sim = new SimulatorKz();
        var klient = new GravirkaKlient(sim);
        await klient.PripojAsync();
        await klient.ZapniObrysAsync(10, 10, 20, 20);
        Assert.True(sim.ObrysBezi);

        var prace = klient.SpustAsync(new BitmapaPaleni(8, 8, [.. Enumerable.Repeat(true, 64)]), 10, 10, new(20, 70));
        await klient.ZastavAsync();
        await prace;

        Assert.False(sim.ObrysBezi);
        Assert.Equal(StavPrace.Zastaveno, klient.Stav);
    }
}
