using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Prace;
using NejeGravirka.Jadro.Protokol;
using NejeGravirka.Jadro.Zarizeni;

namespace NejeGravirka.Testy;

public class PraceTesty
{
    [Fact]
    public void Zkouska_pojezdu_ma_rozjezd_jen_tam_kde_se_vejde()
    {
        var plan = ZkouskaPojezdu.Vytvor();
        Assert.Equal([1, 40, 40], plan.Casti.Select(c => c.Parametry.Vykon));
        Assert.NotNull(Rozjezd.Pro(plan.Casti[1], 100, 0));
        Assert.Null(Rozjezd.Pro(plan.Casti[2], 100, 0));
        Assert.True(plan.CelkemMs < 40_000);
    }

    private static BitmapaPaleni Ctverec(int n) => new(n, n, [.. Enumerable.Repeat(true, n * n)]);

    private static readonly PlatneParametry RozjezdParametry = new(1, 1, 2);

    private static PlanPrace DvaCtverce() => new(12, 4,
        [new(Ctverec(4), 0, 0, new(10, 30)), new(Ctverec(4), 8, 0, new(20, 80))]);

    private static async Task<(GravirkaKlient, SimulatorKz)> PripojAsync(bool bezi)
    {
        var sim = new SimulatorKz { Zrychleni = 1000 };
        if (bezi) sim.Spust();
        var klient = new GravirkaKlient(sim);
        await klient.PripojAsync();
        return (klient, sim);
    }

    [Fact]
    public void Plan_sklada_body_i_casy_za_sebou()
    {
        var plan = DvaCtverce();
        Assert.Equal(32, plan.Nahled.PocetBodu);
        Assert.Equal([0, 1, 2, 3, 15], plan.PoradiBodu[..5]);
        Assert.Equal(8, plan.PoradiBodu[plan.BoduPred(1)]);
        Assert.Equal(plan.CelkemMs, plan.MsPred(1) + plan.Casti[1].Draha.CelkemMs, 6);
        Assert.Equal(0, plan.MsPo(1), 6);
    }

    [Fact]
    public async Task Plan_provede_casti_s_vlastnimi_parametry()
    {
        var (klient, _) = await PripojAsync(true);
        List<StavPrace> stavy = [];
        List<PlatneParametry> parametry = [];
        List<int> casti = [];
        klient.StavZmenen += stavy.Add;
        klient.CastZahajena += casti.Add;
        klient.ZpravaPrijata += z => { if (z is PlatneParametry p && p != RozjezdParametry) parametry.Add(p); };

        await klient.SpustPlanAsync(DvaCtverce(), 5, 50);

        Assert.Equal([0, 1], casti);
        Assert.Equal([(10, 30), (20, 80)], parametry.Select(p => (p.DobaMs, p.Vykon)));
        Assert.Equal([StavPrace.Nahravani, StavPrace.Paleni, StavPrace.DalsiCast, StavPrace.Nahravani, StavPrace.Paleni, StavPrace.Dokonceno], stavy);
        await klient.DisposeAsync();
    }

    [Fact]
    public void Rozjezd_konci_tesne_nad_prvnim_radkem_a_je_slaby()
    {
        var body = new bool[20 * 10];
        body[3 * 20 + 7] = true;
        var r = Rozjezd.Pro(new CastPrace(new(20, 10, body), 5, 100, new(10, 25)), 50, 20)!;
        // První pálený řádek je 20 + 100 + 3.
        Assert.Equal(123, r.Y + r.Bitmapa.Vyska);
        Assert.Equal(62, r.X);
        Assert.Equal((1, 1), (r.Parametry.Vykon, r.Parametry.DobaMs));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(3, false)]
    [InlineData(10, true)]
    public void Rozjezd_se_u_horniho_okraje_zkrati_nebo_vynecha(int y, bool ocekavan)
    {
        var r = Rozjezd.Pro(new CastPrace(Ctverec(8), 0, 0, new(10, 25)), 482, y);
        Assert.Equal(ocekavan, r is not null);
        if (r is not null) Assert.Equal((482, 0, y), (r.X, r.Y, r.Bitmapa.Vyska));
    }

    [Fact]
    public async Task Zastaveni_behem_rozjezdu_nepusti_motiv()
    {
        var (klient, _) = await PripojAsync(true);
        List<PlatneParametry> parametry = [];
        klient.ZpravaPrijata += z =>
        {
            if (z is PlatneParametry p) parametry.Add(p);
            if (z is PrijemUlohy { Krok: 4 }) _ = Task.Run(klient.ZastavAsync);
        };
        await klient.SpustPlanAsync(DvaCtverce(), 100, 100);
        await Task.Delay(400);
        Assert.Equal(StavPrace.Zastaveno, klient.Stav);
        Assert.Equal([RozjezdParametry], parametry);
        await klient.DisposeAsync();
    }

    [Theory]
    [InlineData(StavPrace.Paleni)]
    [InlineData(StavPrace.DalsiCast)]
    [InlineData(StavPrace.Nahravani)]
    public async Task Zastaveni_v_kteremkoli_okamziku_nepusti_dalsi_cast(StavPrace kdy)
    {
        var (klient, _) = await PripojAsync(true);
        List<int> casti = [];
        klient.CastZahajena += casti.Add;
        klient.StavZmenen += s => { if (s == kdy) _ = klient.ZastavAsync(); };

        await klient.SpustPlanAsync(DvaCtverce(), 0, 0);
        await Task.Delay(500);

        Assert.Equal(StavPrace.Zastaveno, klient.Stav);
        Assert.Equal(0, casti[0]);
        Assert.DoesNotContain(casti.Skip(1), i => i > 1);
        await klient.DisposeAsync();
    }

    [Fact]
    public async Task Plan_mimo_plochu_nezacne()
    {
        var (klient, _) = await PripojAsync(false);
        await Assert.ThrowsAsync<ArgumentException>(() => klient.SpustPlanAsync(DvaCtverce(), 480, 0));
        Assert.Equal(StavPrace.Pripraveno, klient.Stav);
    }

    [Fact]
    public async Task Obrys_lze_za_behu_presunout()
    {
        var (klient, sim) = await PripojAsync(false);
        await klient.ZapniObrysAsync(0, 0, 50, 40);
        await klient.ZapniObrysAsync(100, 20, 50, 40);
        Assert.True(sim.ObrysBezi);
        Assert.Equal((100, 20, 50, 40), sim.PosledniObrys);
    }

    [Fact]
    public void Mrizka_ma_vsechny_kombinace_od_nejslabsi()
    {
        var m = TestovaciMrizka.Vytvor([30, 50, 70, 90], [5, 10, 20, 30], 53);
        Assert.Equal(16, m.Policka.Count);
        Assert.Equal(17, m.Plan.Casti.Count);
        var energie = m.Plan.Casti.Skip(1).Select(c => c.Parametry.Vykon * c.Parametry.DobaMs).ToArray();
        Assert.Equal(energie.Order(), energie);
        var p = m.Policka[6];
        Assert.Equal((50, 20), (p.Vykon, p.DobaMs));
        Assert.Same(p, m.NaBode(p.X + 10, p.Y + 10));
        Assert.Null(m.NaBode(p.X - 1, p.Y));
        // Popisky ani políčka se nepřekrývají.
        Assert.Equal(m.Plan.PoradiBodu.Length, m.Plan.Nahled.PocetBodu);
    }

    [Theory]
    [InlineData(27)]
    [InlineData(40)]
    [InlineData(53)]
    public void Mrizka_se_vejde_a_neprekryva_v_kazde_velikosti(int velikost)
    {
        var plan = TestovaciMrizka.Vytvor([30, 50, 70, 100], [5, 10, 20, 30], velikost).Plan;
        Assert.Equal(plan.PoradiBodu.Length, plan.Nahled.PocetBodu);
    }

    [Fact]
    public void Mrizka_ma_v_popiscich_jednotky()
    {
        var popisky = TestovaciMrizka.Vytvor([5], [5], 27).Plan.Casti[0].Bitmapa;
        string Znak(int x, int y) => string.Concat(Enumerable.Range(0, 35).Select(i => popisky.Body[(y + i / 5 * 5) * popisky.Sirka + x + i % 5 * 5] ? '1' : '0'));
        Assert.Equal("00000000001101010101101011010110101", Znak(0, 0));
        Assert.Equal("00000000000111110000011100000111110", Znak(30, 0));
        Assert.Equal("11000110010001000100010001001100011", Znak(30, 43));
    }

    [Fact]
    public void Prilis_velka_nebo_neplatna_mrizka_se_odmitne()
    {
        Assert.Throws<ArgumentException>(() => TestovaciMrizka.Vytvor([10, 20, 30, 40, 50, 60, 70, 80], [5], 60));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestovaciMrizka.Vytvor([110], [5], 40));
        Assert.Throws<ArgumentException>(() => TestovaciMrizka.Vytvor([], [5], 40));
    }

    [Fact]
    public void Podlozka_pokryje_celou_plochu()
    {
        var p = Podlozka.Vytvor();
        Assert.Equal((490, 490), (p.Sirka, p.Vyska));
        Assert.True(p.Body[133 * 490 + 300]); // čára 10 mm
        Assert.InRange(p.PocetBodu, 3000, 12000);
    }

    [Fact]
    public void Materialy_prezijou_ulozeni_a_poskozeny_soubor_se_neztrati()
    {
        var slozka = Directory.CreateTempSubdirectory("neje-test");
        try
        {
            var cesta = Path.Combine(slozka.FullName, "data", "materialy.json");
            var uloziste = new UlozisteMaterialu(cesta);
            Assert.Empty(uloziste.Nacti());
            Material[] materialy = [new("Překližka 4 mm", 20, 70), new("Kůže", 12, 45)];
            uloziste.Uloz(materialy);
            Assert.Equal(materialy, uloziste.Nacti());

            File.WriteAllText(cesta, "{ rozbité");
            Assert.Throws<IOException>(() => uloziste.Nacti());
            Assert.Equal("{ rozbité", File.ReadAllText(cesta + ".poskozeny"));
        }
        finally { slozka.Delete(true); }
    }
}

public class VylepseniTesty
{
    private static BitmapaPaleni Plna(int s, int v) => new(s, v, [.. Enumerable.Repeat(true, s * v)]);

    [Fact]
    public void Navazani_pali_jen_zbytek_od_radku()
    {
        var plan = PlanPrace.OdRadku(Plna(10, 8), 5, new(10, 20));
        Assert.Equal((5, 3), (plan.Casti[0].Y, plan.Casti[0].Bitmapa.Vyska));
        Assert.Equal(5, plan.PrvniRadek);
        Assert.Equal(Enumerable.Range(50, 30), plan.PoradiBodu.Order());
        Assert.Equal((10, 8), (plan.Nahled.Sirka, plan.Nahled.Vyska));
        Assert.Equal(80, PlanPrace.OdRadku(Plna(10, 8), 0, new(10, 20)).PoradiBodu.Length);
    }

    [Fact]
    public void Slozene_motivy_zachovaji_polohu_i_hodnoty()
    {
        var (plan, x, y) = SlozenyTisk.Sloz(
        [
            new("a", Plna(10, 5), 100, 200, new(5, 21)),
            new("prazdny", new(4, 4, new bool[16]), 0, 0, new(5, 21)),
            new("b", Plna(20, 5), 90, 210, new(10, 25))
        ]);
        Assert.Equal((90, 200), (x, y));
        Assert.Equal((20, 15), (plan.Nahled.Sirka, plan.Nahled.Vyska));
        Assert.Equal([(10, 0, 21), (0, 10, 25)], plan.Casti.Select(c => (c.X, c.Y, c.Parametry.Vykon)));
        Assert.Throws<ArgumentException>(() => SlozenyTisk.Sloz([new("p", new(1, 1, [false]), 0, 0, new(5, 5))]));
    }

    [Fact]
    public void Prvni_radek_preskoci_prazdny_zacatek()
    {
        var body = new bool[30];
        body[25] = true;
        Assert.Equal(2, PlanPrace.Jednoduchy(new(10, 3, body), new(5, 5)).PrvniRadek);
        Assert.Null(PlanPrace.Jednoduchy(new(10, 3, new bool[30]), new(5, 5)).PrvniRadek);
    }

    [Theory]
    [InlineData(1, 4096)]
    [InlineData(2, 2048)]
    [InlineData(3, 1408)] // 22 řádků z 64
    public void Hrubsi_kvalita_vynecha_cele_radky(int krok, int bodu)
    {
        var b = PrevodObrazu.Preved(new(4, 4, new byte[16]), 64, 64, new(ZpusobPrevodu.FloydSteinberg, KrokRadku: krok));
        Assert.Equal((64, 64, bodu), (b.Sirka, b.Vyska, b.PocetBodu));
        Assert.All(Enumerable.Range(0, 4096).Where(i => b.Body[i]), i => Assert.Equal(0, i / 64 % krok));
    }

    [Fact]
    public void Zesvetleni_stinu_ubere_body_a_bilou_nezmeni()
    {
        var tmavy = new ObrazSedi(1, 1, [60]);
        int Bodu(int stiny) => PrevodObrazu.Preved(tmavy, 40, 40, new(ZpusobPrevodu.FloydSteinberg, Stiny: stiny)).PocetBodu;
        Assert.True(Bodu(50) < Bodu(0));
        Assert.Equal(0, PrevodObrazu.Preved(new(1, 1, [255]), 40, 40, new(ZpusobPrevodu.FloydSteinberg, Stiny: 100)).PocetBodu);
    }

    [Fact]
    public void Doostreni_zvyrazni_hranu_a_plochu_necha()
    {
        var o = new ObrazSedi(6, 1, [100, 100, 100, 200, 200, 200]).Doostri(50);
        Assert.Equal([100, 100, 200, 200], new[] { o.Body[0], o.Body[1], o.Body[4], o.Body[5] });
        Assert.True(o.Body[2] < 100 && o.Body[3] > 200);
    }

    [Fact]
    public void Vyrez_se_orizne_na_obraz()
    {
        var o = new ObrazSedi(3, 2, [1, 2, 3, 4, 5, 6]);
        Assert.Equal([5, 6], o.Vyrez(1, 1, 10, 10).Body);
    }

    [Theory]
    [InlineData(20, 70, true)]
    [InlineData(10, 40, false)]
    public void Silne_paleni_se_pozna(int doba, int vykon, bool silne) => Assert.Equal(silne, new ParametryPaleni(doba, vykon).JeSilne);

    [Fact]
    public void Json_se_ulozi_nacte_a_poskozeny_odlozi()
    {
        var cesta = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "h.json");
        var soubor = new SouborJson<List<ZaznamTisku>>(cesta);
        Assert.Null(soubor.Nacti());
        List<ZaznamTisku> zaznamy = [new(new DateTime(2026, 12, 28), "Fotka", 27.5, 36.7, 21, 5, 1, "Hotovo", 60000)];
        soubor.Uloz(zaznamy);
        Assert.Equal(zaznamy, soubor.Nacti()!);
        File.WriteAllText(cesta, "{");
        Assert.Null(soubor.Nacti());
        Assert.True(File.Exists(cesta + ".poskozeny"));
        Directory.Delete(Path.GetDirectoryName(cesta)!, true);
    }
}
