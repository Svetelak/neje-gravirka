using System.Buffers.Binary;
using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Protokol;

namespace NejeGravirka.Jadro.Zarizeni;

/// <summary>
/// Gravírka bez laseru: přijímá skutečné bajty protokolu a odpovídá jako zařízení.
/// Identifikace odpovídá skutečnému kusu, průběh úlohy je převzatý z příbuzné NEJE 2 Mini.
/// </summary>
public sealed class SimulatorKz : IPrenos
{
    private static readonly byte[] OdpovedInfo = Convert.FromHexString(
        "FFAA2301011401" + "0C01EA01EA00000000" + "4B4B0000BE00" + "0001C200" + "594E4E59594E594E" + "55");

    private readonly Lock _zamek = new();
    private readonly List<byte> _prikaz = [];
    private readonly CancellationTokenSource _konec = new();
    private Task? _smycka;

    private byte[]? _obraz;
    private int _prijato, _sirka, _vyska;
    public int Vykon => _vykon;
    private int _dobaMs = 6, _vykon = 51, _ukazovatko = 2;
    private BitmapaPaleni? _bitmapa;
    private DrahaPaleni? _draha;
    private double _casPaleniMs, _doZpravyMs = 1000, _teplota = 35;
    private bool _pozastaveno;

    public event Action<byte[]>? DataPrijata;
    public event Action<Exception>? SpojeniZtraceno { add { } remove { } }

    /// <summary>Kolikrát rychleji než ve skutečnosti se pálí.</summary>
    public double Zrychleni { get; set; } = 1;

    /// <summary>Zdržovat zápis jako linka 57600 Bd.</summary>
    public bool SkutecnaRychlostLinky { get; init; }

    /// <summary>Jak dlouho po konci obrysu zařízení zahazuje příkazy, protože ještě dojíždí.</summary>
    public TimeSpan DojezdObrysu { get; init; }

    /// <summary>Zahazovat hlavičky úloh, jako by se cestou ztratily.</summary>
    public bool NeprijimaUlohy { get; init; }
    private DateTime _hluchyDo;

    public bool ObrysBezi { get; private set; }
    /// <summary>Bod, na kterém laser stojí; null = nestojí na zadaném místě.</summary>
    public (int X, int Y)? Bod { get; private set; }
    public (int X, int Y, int Sirka, int Vyska) PosledniObrys { get; private set; }

    /// <summary>Spustí běh v reálném čase. Testy místo toho volají <see cref="Posun"/>.</summary>
    public void Spust() => _smycka ??= Task.Run(async () =>
    {
        using var casovac = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        var hodiny = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            while (await casovac.WaitForNextTickAsync(_konec.Token))
            {
                var uplynulo = hodiny.Elapsed;
                hodiny.Restart();
                Posun(uplynulo);
            }
        }
        catch (OperationCanceledException) { }
    });

    public async Task ZapisAsync(ReadOnlyMemory<byte> data)
    {
        if (SkutecnaRychlostLinky)
            await Task.Delay(TimeSpan.FromSeconds(data.Length * 10 / 57600.0 / Math.Max(1, Math.Sqrt(Zrychleni))));
        var odpovedi = new List<byte[]>();
        lock (_zamek)
            foreach (var b in data.Span) Prijmi(b, odpovedi);
        Odesli(odpovedi);
    }

    public void Posun(TimeSpan cas)
    {
        var odpovedi = new List<byte[]>();
        lock (_zamek)
        {
            var pali = _draha is not null && !_pozastaveno;
            _teplota += ((pali ? 48 : 35) - _teplota) * Math.Min(1, cas.TotalSeconds / 30);
            if (pali) _casPaleniMs += cas.TotalMilliseconds * Zrychleni;
            _doZpravyMs -= cas.TotalMilliseconds;

            if (pali && _casPaleniMs >= _draha!.CelkemMs)
            {
                _draha = null;
                odpovedi.Add([0xFF, 0xAA, 0x08, 0x0C, 0x01, 0x01, 0x00, 0x55]);
                odpovedi.Add(Stav(0));
            }
            else if (_doZpravyMs <= 0)
            {
                _doZpravyMs = 1000;
                odpovedi.Add(pali ? Prubeh() : [0xFF, 0xAA, 0x0B, 0x0B, 0x02, (byte)_teplota, 0xFF, 0xFF, 0xFF, 0x00, 0x55]);
            }
        }
        Odesli(odpovedi);
    }

    public async ValueTask DisposeAsync()
    {
        await _konec.CancelAsync();
        if (_smycka is not null) await _smycka;
        _konec.Dispose();
    }

    private void Odesli(List<byte[]> odpovedi)
    {
        foreach (var o in odpovedi) DataPrijata?.Invoke(o);
    }

    private void Prijmi(byte b, List<byte[]> odpovedi)
    {
        if (_obraz is not null)
        {
            _obraz[_prijato++] = b;
            if (_prijato % (_obraz.Length / 4 + 1) == 0)
                odpovedi.Add([0xFF, 0xAA, 0x08, 0x04, 0x01, 0x03, (byte)(_prijato * 100L / _obraz.Length), 0x55]);
            if (_prijato < _obraz.Length) return;
            _bitmapa = BitmapaPaleni.DekodujHada(_sirka, _vyska, _obraz);
            _draha = new DrahaPaleni(_bitmapa, _dobaMs);
            _obraz = null;
            _casPaleniMs = 0;
            _pozastaveno = false;
            odpovedi.Add([0xFF, 0xAA, 0x08, 0x04, 0x01, 0x04, 0x01, 0x55]);
            odpovedi.Add(Stav(0x50));
            return;
        }

        _prikaz.Add(b);
        if (_prikaz[0] != 0xFF) { _prikaz.Clear(); return; }
        if (_prikaz.Count == 4 && _prikaz[1] == 0x09)
        {
            if (_prikaz[2] == 0x5A && _prikaz[3] == 0xA5) odpovedi.Add([0xFF, 0x02, 0x14, 0x01]);
            _prikaz.Clear();
        }
        else if (_prikaz.Count >= 3 && _prikaz[1] == 0xAA && _prikaz.Count >= _prikaz[2])
        {
            Vykonej([.. _prikaz], odpovedi);
            _prikaz.Clear();
        }
    }

    private void Vykonej(byte[] p, List<byte[]> odpovedi)
    {
        if (p.Length < 6 || p[^1] != 0x55 || DateTime.UtcNow < _hluchyDo) return;
        switch (p[3])
        {
            case 0x01:
                odpovedi.Add(OdpovedInfo);
                odpovedi.Add(Parametry());
                odpovedi.Add(Stav(0));
                break;
            case 0x03:
                (_dobaMs, _vykon, _ukazovatko) = (p[5], p[6], p[7]);
                odpovedi.Add(Parametry());
                break;
            case 0x05:
                if (ObrysBezi && p[6] != 0x02) _hluchyDo = DateTime.UtcNow + DojezdObrysu;
                ObrysBezi = p[6] == 0x02;
                int U16(int i) => BinaryPrimitives.ReadUInt16BigEndian(p.AsSpan(i));
                Bod = p[6] == 0x01 ? (U16(7), U16(9)) : null;
                if (ObrysBezi)
                {
                    PosledniObrys = (U16(7), U16(9), U16(11), U16(13));
                }
                break;
            case 0x04 when !NeprijimaUlohy:
                _sirka = BinaryPrimitives.ReadUInt16BigEndian(p.AsSpan(19));
                _vyska = BinaryPrimitives.ReadUInt16BigEndian(p.AsSpan(13));
                _obraz = new byte[BinaryPrimitives.ReadInt32BigEndian(p.AsSpan(15))];
                _prijato = 0;
                ObrysBezi = false;
                Bod = null;
                odpovedi.Add([0xFF, 0xAA, 0x08, 0x04, 0x01, 0x02, 0x01, 0x55]);
                break;
            case 0x02 when _draha is not null:
                if (p[6] == 0x02) _draha = null; else _pozastaveno = p[6] == 0x00;
                odpovedi.Add(Stav(_draha is null ? (byte)0 : _pozastaveno ? (byte)2 : (byte)0x50));
                break;
        }
    }

    private byte[] Parametry() =>
        [0xFF, 0xAA, 0x0B, 0x03, 0x01, (byte)_dobaMs, (byte)_vykon, (byte)_ukazovatko, 0, 0, 0x55];

    private static byte[] Stav(byte kod) => [0xFF, 0xAA, 0x10, 0x02, 0x01, 0x01, kod, 0, 0, 0, 0, 0, 0, 0, 0, 0x55];

    private byte[] Prubeh()
    {
        var hotovo = _draha!.HotovoVCase(_casPaleniMs);
        var index = _draha.Body[Math.Max(0, hotovo - 1)];
        var r = new byte[] { 0xFF, 0xAA, 0x0E, 0x0D, 0x02, 0x25, (byte)(hotovo * 100L / _draha.Body.Length), 0, 0, 0, 0, 0, 0, 0x55 };
        BinaryPrimitives.WriteUInt16BigEndian(r.AsSpan(7), (ushort)Math.Min(ushort.MaxValue, _casPaleniMs / 1000));
        BinaryPrimitives.WriteUInt16BigEndian(r.AsSpan(9), (ushort)(index % _sirka));
        BinaryPrimitives.WriteUInt16BigEndian(r.AsSpan(11), (ushort)(index / _sirka));
        return r;
    }
}
