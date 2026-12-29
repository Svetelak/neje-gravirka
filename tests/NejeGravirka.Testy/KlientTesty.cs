using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Protokol;
using NejeGravirka.Jadro.Zarizeni;

namespace NejeGravirka.Testy;

public class KlientTesty
{
    private static readonly ParametryPaleni Parametry = new(20, 70);

    private static BitmapaPaleni Ctverec(int n) => new(n, n, [.. Enumerable.Repeat(true, n * n)]);

    private static async Task<(GravirkaKlient, SimulatorKz)> PripojAsync()
    {
        var sim = new SimulatorKz();
        var klient = new GravirkaKlient(sim);
        await klient.PripojAsync();
        return (klient, sim);
    }

    [Fact]
    public async Task Cela_prace_projde_vsemi_stavy()
    {
        var (klient, sim) = await PripojAsync();
        List<StavPrace> stavy = [];
        List<PrubehPaleni> prubeh = [];
        klient.StavZmenen += stavy.Add;
        klient.ZpravaPrijata += z => { if (z is PrubehPaleni p) prubeh.Add(p); };

        await klient.SpustAsync(Ctverec(20), 10, 10, Parametry);
        for (var i = 0; i < 200 && klient.Stav == StavPrace.Paleni; i++) sim.Posun(TimeSpan.FromMilliseconds(100));

        Assert.Equal([StavPrace.Nahravani, StavPrace.Paleni, StavPrace.Dokonceno], stavy);
        Assert.InRange(prubeh.Count, 5, 12);
        Assert.Equal(prubeh.Select(p => p.Y).Order(), prubeh.Select(p => p.Y));
        Assert.True(klient.LzeZacit);
    }

    [Fact]
    public async Task Zastaveni_behem_nahravani_skonci_az_po_odeslani_prikazu()
    {
        List<string> zaznam = [];
        var klient = new GravirkaKlient(new SimulatorKz()) { Zaznam = z => { lock (zaznam) zaznam.Add(z); } };
        await klient.PripojAsync();
        Task<StavPrace>? zastaveno = null;
        async Task<StavPrace> Zastav() { await klient.ZastavAsync(); return klient.Stav; }
        klient.NahranoZmeneno += _ => zastaveno ??= Zastav();

        await klient.SpustAsync(Ctverec(100), 10, 10, Parametry);

        Assert.Equal(StavPrace.Zastaveno, await zastaveno!);
        Assert.Contains("-> " + Convert.ToHexString(PrikazyKz.Zastavit), zaznam);
    }

    [Fact]
    public async Task Ztrata_spojeni_zrusi_i_obrys()
    {
        var prenos = new OdpojitelnyPrenos();
        var klient = new GravirkaKlient(prenos);
        await klient.PripojAsync();
        await klient.ZapniObrysAsync(0, 0, 50, 50);
        prenos.Odpoj();
        Assert.Equal((StavPrace.Chyba, false), (klient.Stav, klient.ObrysBezi));
    }

    private sealed class OdpojitelnyPrenos : IPrenos
    {
        private readonly SimulatorKz _sim = new();
        public event Action<byte[]>? DataPrijata { add => _sim.DataPrijata += value; remove => _sim.DataPrijata -= value; }
        public event Action<Exception>? SpojeniZtraceno;
        public Task ZapisAsync(ReadOnlyMemory<byte> data) => _sim.ZapisAsync(data);
        public ValueTask DisposeAsync() => _sim.DisposeAsync();
        public void Odpoj() => SpojeniZtraceno?.Invoke(new IOException("odpojeno"));
    }

    [Fact]
    public async Task Uloha_pocka_az_gravirka_dojede_obrys()
    {
        var sim = new SimulatorKz { DojezdObrysu = TimeSpan.FromSeconds(2) };
        var klient = new GravirkaKlient(sim);
        await klient.PripojAsync();
        await klient.ZapniObrysAsync(0, 0, 300, 300);

        await klient.SpustAsync(Ctverec(20), 10, 10, Parametry);
        Assert.Equal(StavPrace.Paleni, klient.Stav);
        for (var i = 0; i < 200 && klient.Stav == StavPrace.Paleni; i++) sim.Posun(TimeSpan.FromMilliseconds(100));
        Assert.Equal(StavPrace.Dokonceno, klient.Stav);
    }

    [Fact]
    public async Task Neprijata_uloha_neposle_data_a_ohlasi_chybu()
    {
        var sim = new SimulatorKz { NeprijimaUlohy = true };
        List<string> zaznam = [];
        var klient = new GravirkaKlient(sim) { Zaznam = zaznam.Add };
        await klient.PripojAsync();

        await Assert.ThrowsAsync<IOException>(() => klient.SpustAsync(Ctverec(80), 0, 0, Parametry));
        Assert.Equal(StavPrace.Chyba, klient.Stav);
        Assert.DoesNotContain(zaznam, r => r.Contains("data"));
    }

    [Fact]
    public async Task Vykon_lze_zmenit_jen_behem_paleni()
    {
        var (klient, sim) = await PripojAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => klient.ZmenParametryAsync(new(10, 40)));

        await klient.SpustAsync(Ctverec(30), 0, 0, new(10, 20));
        sim.Posun(TimeSpan.FromSeconds(1));
        Assert.True(await klient.ZmenParametryAsync(new(10, 40)));
        Assert.Equal(40, sim.Vykon);
        Assert.Equal(StavPrace.Paleni, klient.Stav);

        await klient.PozastavAsync();
        Assert.True(await klient.ZmenParametryAsync(new(10, 30)));
        Assert.Equal(StavPrace.Pozastaveno, klient.Stav);
    }

    [Fact]
    public void Prubeh_po_zmene_navaze_na_hotove_body()
    {
        var draha = new DrahaPaleni(Ctverec(30), 5);
        var prubeh = new PlynulyPrubeh(draha, 1000, 450);
        prubeh.Posun(1016, false);
        Assert.Equal(450, prubeh.Hotovo);
        prubeh.Hlaseni(29, 20, 2000);
        for (var t = 2016; t < 4000; t += 16) prubeh.Posun(t, false);
        Assert.True(prubeh.Hotovo > 600);
    }

    [Fact]
    public async Task Pauza_zastavi_postup_a_pokracovani_ho_obnovi()
    {
        var (klient, sim) = await PripojAsync();
        PrubehPaleni? posledni = null;
        klient.ZpravaPrijata += z => posledni = z as PrubehPaleni ?? posledni;
        await klient.SpustAsync(Ctverec(30), 0, 0, Parametry);
        sim.Posun(TimeSpan.FromSeconds(1));
        var pred = posledni;

        await klient.PozastavAsync();
        sim.Posun(TimeSpan.FromSeconds(60));
        Assert.Equal(StavPrace.Pozastaveno, klient.Stav);
        Assert.Equal(pred, posledni);

        await klient.PokracujAsync();
        sim.Posun(TimeSpan.FromSeconds(1));
        Assert.NotEqual(pred, posledni);
    }

    [Fact]
    public async Task Zastaveni_ukonci_praci()
    {
        var (klient, sim) = await PripojAsync();
        await klient.SpustAsync(Ctverec(30), 0, 0, Parametry);
        await klient.ZastavAsync();
        sim.Posun(TimeSpan.FromMinutes(5));
        Assert.Equal(StavPrace.Zastaveno, klient.Stav);
    }

    [Fact]
    public async Task Zastaveni_behem_nahravani_doplni_data_a_nepali()
    {
        var (klient, sim) = await PripojAsync();
        var pali = false;
        var zastavit = true;
        klient.NahranoZmeneno += p =>
        {
            if (p < 0.3 || !zastavit) return;
            zastavit = false;
            _ = klient.ZastavAsync(); // skončí až po nahrání, čekat na něj tady nejde
        };
        klient.StavZmenen += s => pali |= s == StavPrace.Paleni;
        await klient.SpustAsync(Ctverec(200), 0, 0, Parametry);

        Assert.Equal(StavPrace.Zastaveno, klient.Stav);
        Assert.False(pali);
        // Kdyby gravírka zůstala viset uprostřed obrazu, další práce by neprošla.
        await klient.SpustAsync(Ctverec(5), 0, 0, Parametry);
        sim.Posun(TimeSpan.FromMinutes(1));
        Assert.Equal(StavPrace.Dokonceno, klient.Stav);
    }

    [Fact]
    public async Task Neplatne_zadani_nic_neodesle()
    {
        var (klient, _) = await PripojAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => klient.SpustAsync(new(5, 5, new bool[25]), 0, 0, Parametry));
        await Assert.ThrowsAsync<ArgumentException>(() => klient.SpustAsync(Ctverec(10), 485, 0, Parametry));
        Assert.Equal(StavPrace.Pripraveno, klient.Stav);
    }

    [Fact]
    public async Task Obrys_se_pred_palenim_vypne()
    {
        var (klient, sim) = await PripojAsync();
        await klient.ZapniObrysAsync(0, 0, 50, 50);
        Assert.True(sim.ObrysBezi);
        await klient.SpustAsync(Ctverec(5), 0, 0, Parametry);
        Assert.False(sim.ObrysBezi);
        Assert.False(klient.ObrysBezi);
    }

    [Fact]
    public async Task Mlcici_zarizeni_ohlasi_chybu()
    {
        await using var klient = new GravirkaKlient(new MlciciPrenos());
        await Assert.ThrowsAsync<IOException>(klient.PripojAsync);
        Assert.Equal(StavPrace.Odpojeno, klient.Stav);
    }

    [Fact]
    public void Plynuly_prubeh_sleduje_hlaseni_a_nevraci_se()
    {
        // Zařízení je dvakrát pomalejší než odhad.
        var draha = new DrahaPaleni(Ctverec(60), 20);
        var prubeh = new PlynulyPrubeh(draha, 0);
        double predchozi = 0;
        for (var ms = 16; ms <= 60_000; ms += 16)
        {
            if (ms % 1008 == 0)
            {
                var bod = draha.Body[draha.HotovoVCase(ms / 2.0) - 1];
                prubeh.Hlaseni(bod % 60, bod / 60, ms);
            }
            prubeh.Posun(ms, false);
            Assert.True(prubeh.Podil >= predchozi);
            predchozi = prubeh.Podil;
        }
        Assert.False(prubeh.JeOdhad);
        Assert.InRange(prubeh.Podil * draha.CelkemMs, 28_500, 31_000);
        Assert.InRange(prubeh.ZbyvaMs, (draha.CelkemMs - 30_000) * 2 * 0.9, (draha.CelkemMs - 30_000) * 2 * 1.1);
    }

    [Fact]
    public void Bez_hlaseni_se_prubeh_odhaduje_a_sam_neskonci()
    {
        var prubeh = new PlynulyPrubeh(new DrahaPaleni(Ctverec(20), 20), 0);
        for (var ms = 0; ms < 2000; ms += 16) prubeh.Posun(ms, false);
        Assert.Equal(0, prubeh.Hotovo);
        for (var ms = 2000; ms < 60_000; ms += 16) prubeh.Posun(ms, false);
        Assert.True(prubeh.JeOdhad);
        Assert.InRange(prubeh.Podil, 0.98, 0.999);
        prubeh.Dokonci();
        Assert.Equal(1, prubeh.Podil);
    }

    private sealed class MlciciPrenos : IPrenos
    {
        public event Action<byte[]>? DataPrijata { add { } remove { } }
        public event Action<Exception>? SpojeniZtraceno { add { } remove { } }
        public Task ZapisAsync(ReadOnlyMemory<byte> data) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
