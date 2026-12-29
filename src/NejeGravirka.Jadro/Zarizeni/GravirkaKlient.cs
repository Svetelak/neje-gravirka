using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Prace;
using NejeGravirka.Jadro.Protokol;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.Jadro.Zarizeni;

public enum StavPrace { Odpojeno, Pripraveno, Nahravani, Paleni, Pozastaveno, DalsiCast, Dokonceno, Zastaveno, Chyba }

/// <summary>Řídí gravírku přes libovolný přenos. Události chodí z libovolného vlákna.</summary>
public sealed class GravirkaKlient : IAsyncDisposable
{
    private const int VelikostBloku = 256;
    private static readonly TimeSpan Odezva = TimeSpan.FromSeconds(1.5);

    // Celá smyčka velkého obrysu může trvat i několik sekund a gravírka při ní příkazy nemusí číst.
    private const int PokusuOParametry = 20;
    private static readonly TimeSpan PrijetiUlohy = TimeSpan.FromSeconds(5);

    private readonly IPrenos _prenos;
    private readonly ParserRamcu _parser = new();
    private readonly Lock _zamek = new();
    private readonly SemaphoreSlim _zapis = new(1, 1);
    private readonly SemaphoreSlim _umisteni = new(1, 1);
    private bool _objizdi;
    private readonly List<(Func<ZpravaKz, bool> Podminka, TaskCompletionSource<ZpravaKz> Zdroj)> _cekajici = [];
    private CancellationTokenSource? _zruseniNahravani;
    private TaskCompletionSource _konecNahravani = new();
    private bool _prisloHlaseni;
    private int _telemetriiBezHlaseni;
    private int _zbyvaCasti;
    private volatile bool _rozjezd;
    private StavPrace _oznamenyStav = StavPrace.Odpojeno;

    public GravirkaKlient(IPrenos prenos)
    {
        _prenos = prenos;
        _prenos.DataPrijata += ZpracujData;
        _prenos.SpojeniZtraceno += PriZtrateSpojeni;
    }

    public event Action<StavPrace>? StavZmenen;
    public event Action<ZpravaKz>? ZpravaPrijata;

    /// <summary>Kam zapisovat odeslané příkazy a přijaté zprávy.</summary>
    public Action<string>? Zaznam { get; init; }

    /// <summary>Začíná část plánu s daným pořadím.</summary>
    public event Action<int>? CastZahajena;

    /// <summary>Podíl odeslaných dat motivu 0–1.</summary>
    public event Action<double>? NahranoZmeneno;

    public StavPrace Stav { get; private set; } = StavPrace.Odpojeno;
    public InfoZarizeni? Info { get; private set; }

    /// <summary>Laser ukazuje umístění: objíždí obrys, nebo svítí na jednom bodu.</summary>
    public bool ObrysBezi { get; private set; }
    public bool LzeZacit => Stav is StavPrace.Pripraveno or StavPrace.Dokonceno or StavPrace.Zastaveno;

    public async Task PripojAsync()
    {
        await PosliAsync(PrikazyKz.Navazani);
        await Task.Delay(100);
        Info = await PosliACekejAsync(PrikazyKz.Identifikace, z => z is InfoZarizeni) as InfoZarizeni
               ?? throw new IOException(T("Gravírka neodpověděla na identifikaci. Je zapnutá?"));
        if (Info.Sirka != PrikazyKz.VelikostPlochy || Info.Vyska != PrikazyKz.VelikostPlochy)
            throw new IOException(F($"Nepodporovaná plocha {Info.Sirka}×{Info.Vyska}."));
        NastavStav(StavPrace.Pripraveno);
    }

    /// <summary>Lze volat opakovaně, obrys se přesune.</summary>
    public async Task ZapniObrysAsync(int x, int y, int sirka, int vyska)
    {
        await _umisteni.WaitAsync();
        try
        {
            OverPripravenost();
            await PosliAsync(PrikazyKz.Obrys(x, y, sirka, vyska));
            ObrysBezi = _objizdi = true;
        }
        finally { _umisteni.Release(); }
    }

    /// <summary>Zastaví světlo laseru na jednom bodu plochy.</summary>
    public async Task UkazBodAsync(int x, int y)
    {
        await _umisteni.WaitAsync();
        try
        {
            OverPripravenost();
            var prikaz = PrikazyKz.Bod(x, y);
            if (_objizdi)
            {
                await PosliAsync(PrikazyKz.KonecObrysu);
                ObrysBezi = _objizdi = false;
                await Task.Delay(300);
                OverPripravenost();
            }
            await PosliAsync(prikaz);
            ObrysBezi = true;
        }
        finally { _umisteni.Release(); }
    }

    public async Task VypniObrysAsync()
    {
        await _umisteni.WaitAsync();
        try
        {
            if (!ObrysBezi) return;
            await PosliAsync(PrikazyKz.KonecObrysu);
            ObrysBezi = _objizdi = false;
        }
        finally { _umisteni.Release(); }
    }

    /// <summary>Provede všechny části za sebou; skončí až s koncem práce nebo po zastavení.</summary>
    public async Task SpustPlanAsync(PlanPrace plan, int x, int y)
    {
        // Chyba v kterékoli části se musí ukázat dřív, než se začne pálit.
        foreach (var c in plan.Casti)
        {
            PrikazyKz.Parametry(c.Parametry);
            PrikazyKz.HlavickaUlohy(x + c.X, y + c.Y, c.Bitmapa);
        }
        for (var i = 0; i < plan.Casti.Count; i++)
        {
            var c = plan.Casti[i];
            CastZahajena?.Invoke(i);
            var zbyva = plan.Casti.Count - 1 - i;
            var pokracovani = i > 0;
            if (Rozjezd.Pro(c, x, y) is { } r)
            {
                if (!await ProvedRozjezdAsync(r, zbyva + 1, pokracovani)) return;
                pokracovani = true;
            }
            if (!await SpustCastAsync(c.Bitmapa, x + c.X, y + c.Y, c.Parametry, zbyva, pokracovani)) return;
            while (Stav is StavPrace.Nahravani or StavPrace.Paleni or StavPrace.Pozastaveno) await Task.Delay(50);
            if (Stav != StavPrace.DalsiCast) return;
            // Po dokončení ještě dojde hlášení 100 %, které nesmí spadnout do další části.
            await Task.Delay(300);
        }
    }

    /// <summary>Navenek se tváří jako nahrávání, protože na materiálu nic nevzniká.</summary>
    private async Task<bool> ProvedRozjezdAsync(CastPrace rozjezd, int zbyvaCasti, bool pokracovani)
    {
        _rozjezd = true;
        try
        {
            if (!await SpustCastAsync(rozjezd.Bitmapa, rozjezd.X, rozjezd.Y, rozjezd.Parametry, zbyvaCasti, pokracovani)) return false;
            while (Stav is StavPrace.Nahravani or StavPrace.Paleni or StavPrace.Pozastaveno) await Task.Delay(20);
            if (Stav != StavPrace.DalsiCast) return false;
            await Task.Delay(300);
            return Stav == StavPrace.DalsiCast;
        }
        finally { _rozjezd = false; }
    }

    /// <summary>Nahraje motiv; gravírka po přijetí dat začne sama pálit.</summary>
    public Task SpustAsync(BitmapaPaleni bitmapa, int x, int y, ParametryPaleni parametry) =>
        SpustCastAsync(bitmapa, x, y, parametry, 0, false);

    /// <returns>false, pokud byla práce mezitím zastavená</returns>
    private async Task<bool> SpustCastAsync(BitmapaPaleni bitmapa, int x, int y, ParametryPaleni parametry, int zbyvaCasti, bool pokracovani)
    {
        if (x >= 0 && x < PrikazyKz.VelikostPlochy) bitmapa = bitmapa.DoplnNaBajty(PrikazyKz.VelikostPlochy - x);
        // Obojí se ověří dřív, než cokoli odejde do zařízení.
        var prikazParametry = PrikazyKz.Parametry(parametry);
        var hlavicka = PrikazyKz.HlavickaUlohy(x, y, bitmapa);
        if (bitmapa.PocetBodu == 0) throw new InvalidOperationException(T("Motiv neobsahuje žádný bod k vypálení."));
        if (!pokracovani) OverPripravenost();

        using var zruseni = new CancellationTokenSource();
        lock (_zamek)
        {
            // Zastavení mohlo přijít těsně před začátkem další části.
            if (pokracovani && Stav != StavPrace.DalsiCast) return false;
            _zbyvaCasti = zbyvaCasti;
            Stav = StavPrace.Nahravani;
            _zruseniNahravani = zruseni;
            _konecNahravani = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _prisloHlaseni = false;
            _telemetriiBezHlaseni = 0;
        }
        OznamStav(StavPrace.Nahravani);
        try
        {
            if (ObrysBezi)
            {
                await VypniObrysAsync();
                // Hlava může ještě dojíždět obrys; zařízení jeho konec nepotvrzuje.
                await Task.Delay(300);
            }
            var potvrzeno = false;
            for (var i = 0; i < PokusuOParametry && !potvrzeno && !zruseni.IsCancellationRequested; i++)
                potvrzeno = await PosliACekejAsync(prikazParametry,
                    z => z is PlatneParametry p && p.DobaMs == parametry.DobaMs && p.Vykon == parametry.Vykon) is not null;
            if (zruseni.IsCancellationRequested) { NastavStav(StavPrace.Zastaveno); return false; }
            if (!potvrzeno) throw new IOException(T("Gravírka neodpovídá, nic se nepálí. Vypni ji a zapni a znovu ji připoj."));

            // Bez potvrzení by se data ztratila, nebo by gravírka zůstala čekat na jejich zbytek.
            if (await PosliACekejAsync(hlavicka, z => z is PrijemUlohy { Krok: 2 }, PrijetiUlohy) is null)
                throw new IOException(T("Gravírka úlohu nepřijala, nic se nepálí. Vypni ji a zapni a znovu ji připoj."));

            var data = bitmapa.ZakodujHadem();
            var prijeti = Zaregistruj(z => z is PrijemUlohy { Krok: 4 } or PrubehPaleni);
            for (var i = 0; i < data.Length; i += VelikostBloku)
            {
                // Gravírka čeká na celý obraz, zbytek se proto doplní prázdnými body.
                if (zruseni.IsCancellationRequested) Array.Clear(data, i, data.Length - i);
                await PosliAsync(data.AsMemory(i, Math.Min(VelikostBloku, data.Length - i)));
                if (!_rozjezd) NahranoZmeneno?.Invoke(Math.Min(1, (i + VelikostBloku) / (double)data.Length));
            }
            await CekejAsync(prijeti, TimeSpan.FromSeconds(5));

            bool zrusit;
            lock (_zamek)
            {
                zrusit = zruseni.IsCancellationRequested;
                _zruseniNahravani = null;
            }
            if (zrusit)
            {
                await PosliAsync(PrikazyKz.Zastavit);
                NastavStav(StavPrace.Zastaveno);
            }
            else if (Stav == StavPrace.Nahravani)
                // I bez potvrzení je bezpečnější předpokládat, že laser běží.
                NastavStav(StavPrace.Paleni);
            return !zrusit;
        }
        catch
        {
            NastavStav(StavPrace.Chyba);
            throw;
        }
        finally
        {
            lock (_zamek) _zruseniNahravani = null;
            _konecNahravani.TrySetResult();
        }
    }

    /// <summary>Pošle nové hodnoty během pálení. Zda je gravírka opravdu použije, se teprve ověřuje.</summary>
    /// <returns>true, pokud je gravírka vrátila zpět</returns>
    public async Task<bool> ZmenParametryAsync(ParametryPaleni parametry)
    {
        var prikaz = PrikazyKz.Parametry(parametry);
        // Během nahrávání by se příkaz stal součástí obrazu.
        if (Stav is not (StavPrace.Paleni or StavPrace.Pozastaveno)) throw new InvalidOperationException(T("Hodnoty lze měnit jen během pálení."));
        return await PosliACekejAsync(prikaz,
            z => z is PlatneParametry p && p.DobaMs == parametry.DobaMs && p.Vykon == parametry.Vykon) is not null;
    }

    public async Task PozastavAsync()
    {
        if (Stav != StavPrace.Paleni) return;
        await PosliAsync(PrikazyKz.Pozastavit);
        NastavStav(StavPrace.Pozastaveno);
    }

    public async Task PokracujAsync()
    {
        if (Stav != StavPrace.Pozastaveno) return;
        await PosliAsync(PrikazyKz.Pokracovat);
        NastavStav(StavPrace.Paleni);
    }

    /// <summary>Během nahrávání skončí, až když je zastavení opravdu odeslané; dřív se spojení nesmí zavřít.</summary>
    public async Task ZastavAsync()
    {
        bool meziCastmi;
        Task? nahravani = null;
        lock (_zamek)
        {
            if (_zruseniNahravani is not null)
            {
                // Příkaz uprostřed dat by gravírka vzala jako část obrazu; zastavení dokončí SpustCastAsync.
                _zruseniNahravani.Cancel();
                nahravani = _konecNahravani.Task;
            }
            meziCastmi = Stav == StavPrace.DalsiCast;
            if (meziCastmi) Stav = StavPrace.Zastaveno;
        }
        if (nahravani is not null)
        {
            await nahravani;
            return;
        }
        if (meziCastmi)
        {
            OznamStav(StavPrace.Zastaveno);
            return;
        }
        if (Stav is not (StavPrace.Paleni or StavPrace.Pozastaveno or StavPrace.Chyba)) return;
        await PosliAsync(PrikazyKz.Zastavit);
        NastavStav(StavPrace.Zastaveno);
    }

    public async ValueTask DisposeAsync()
    {
        _prenos.DataPrijata -= ZpracujData;
        _prenos.SpojeniZtraceno -= PriZtrateSpojeni;
        await _prenos.DisposeAsync();
    }

    private void PriZtrateSpojeni(Exception e)
    {
        // Obrys už vypnout nejde, stav by jinak zůstal viset.
        ObrysBezi = _objizdi = false;
        NastavStav(StavPrace.Chyba);
    }

    private void OverPripravenost()
    {
        if (!LzeZacit) throw new InvalidOperationException(F($"Gravírka teď nemůže začít (stav {Stav})."));
    }

    private void NastavStav(StavPrace stav)
    {
        lock (_zamek)
        {
            if (Stav == stav) return;
            Stav = stav;
        }
        OznamStav(stav);
    }

    private void OznamStav(StavPrace stav)
    {
        lock (_zamek)
        {
            if (stav == _oznamenyStav || (_rozjezd && (stav is StavPrace.Paleni or StavPrace.DalsiCast))) return;
            _oznamenyStav = stav;
        }
        Zaznam?.Invoke($"== {stav}");
        StavZmenen?.Invoke(stav);
    }

    private async Task PosliAsync(ReadOnlyMemory<byte> data)
    {
        await _zapis.WaitAsync();
        Zaznam?.Invoke(data.Length <= 32 ? $"-> {Convert.ToHexString(data.Span)}" : $"-> data {data.Length} B");
        try { await _prenos.ZapisAsync(data); }
        finally { _zapis.Release(); }
    }

    private async Task<ZpravaKz?> PosliACekejAsync(byte[] prikaz, Func<ZpravaKz, bool> podminka, TimeSpan? limit = null)
    {
        var odpoved = Zaregistruj(podminka);
        await PosliAsync(prikaz);
        return await CekejAsync(odpoved, limit ?? Odezva);
    }

    private TaskCompletionSource<ZpravaKz> Zaregistruj(Func<ZpravaKz, bool> podminka)
    {
        var zdroj = new TaskCompletionSource<ZpravaKz>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_zamek) _cekajici.Add((podminka, zdroj));
        return zdroj;
    }

    private async Task<ZpravaKz?> CekejAsync(TaskCompletionSource<ZpravaKz> zdroj, TimeSpan limit)
    {
        await Task.WhenAny(zdroj.Task, Task.Delay(limit));
        lock (_zamek) _cekajici.RemoveAll(c => c.Zdroj == zdroj);
        return zdroj.Task.IsCompletedSuccessfully ? await zdroj.Task : null;
    }

    private StavPrace PoCasti() => _zbyvaCasti > 0 ? StavPrace.DalsiCast : StavPrace.Dokonceno;

    private void ZpracujData(byte[] data)
    {
        IReadOnlyList<byte[]> ramce;
        lock (_zamek) ramce = _parser.Pridej(data);
        foreach (var ramec in ramce)
        {
            Zaznam?.Invoke($"<- {Convert.ToHexString(ramec)}");
            Zpracuj(ZpravaKz.Precti(ramec));
        }
    }

    private void Zpracuj(ZpravaKz zprava)
    {
        StavPrace? novy = null;
        lock (_zamek)
        {
            var pracuje = Stav is StavPrace.Nahravani or StavPrace.Paleni or StavPrace.Pozastaveno;
            switch (zprava)
            {
                case PrubehPaleni:
                    _prisloHlaseni = true;
                    _telemetriiBezHlaseni = 0;
                    if (Stav == StavPrace.Nahravani && _zruseniNahravani?.IsCancellationRequested != true) novy = StavPrace.Paleni;
                    break;
                case UdalostZarizeni { Kod: 1 } when pracuje && _zruseniNahravani?.IsCancellationRequested != true:
                    novy = PoCasti();
                    break;
                case UdalostZarizeni { Kod: 2 or 3 } when Stav == StavPrace.Paleni:
                    novy = StavPrace.Pozastaveno;
                    break;
                // Záloha podle programu pro KZ3000: jen telemetrie bez průběhu znamená konec práce.
                case Telemetrie when Stav == StavPrace.Paleni && _prisloHlaseni && ++_telemetriiBezHlaseni >= 5:
                    novy = PoCasti();
                    break;
            }
            foreach (var c in _cekajici)
                if (c.Podminka(zprava)) c.Zdroj.TrySetResult(zprava);
        }
        ZpravaPrijata?.Invoke(zprava);
        if (novy is { } s) NastavStav(s);
    }
}
