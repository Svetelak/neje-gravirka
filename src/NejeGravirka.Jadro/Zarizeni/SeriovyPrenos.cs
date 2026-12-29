using System.IO.Ports;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.Jadro.Zarizeni;

/// <summary>Spojení se skutečnou gravírkou přes převodník CH340.</summary>
public sealed class SeriovyPrenos : IPrenos
{
    private readonly SerialPort _port;
    private readonly Thread _cteni;
    private volatile bool _konec;

    public SeriovyPrenos(string nazevPortu)
    {
        _port = new SerialPort(nazevPortu, 57600, Parity.None, 8, StopBits.One)
        {
            Handshake = Handshake.None,
            // Bez DTR/RTS gravírka při prvním pokusu neodpovídala.
            DtrEnable = true,
            RtsEnable = true,
            WriteTimeout = 3000,
            WriteBufferSize = 4096
        };
        try { _port.Open(); }
        catch (UnauthorizedAccessException e)
        {
            throw new IOException(F($"Port {nazevPortu} používá jiný program."), e);
        }
        catch (FileNotFoundException e)
        {
            throw new IOException(F($"Port {nazevPortu} není dostupný. Je gravírka připojená a zapnutá?"), e);
        }
        _cteni = new Thread(Cti) { IsBackground = true, Name = "Čtení z gravírky" };
        _cteni.Start();
    }

    public event Action<byte[]>? DataPrijata;
    public event Action<Exception>? SpojeniZtraceno;

    public static string[] DostupnePorty() => [.. SerialPort.GetPortNames().Distinct().Order()];

    public async Task ZapisAsync(ReadOnlyMemory<byte> data)
    {
        try
        {
            await Task.Run(() => _port.Write(data.ToArray(), 0, data.Length));
        }
        catch (Exception e) when (e is UnauthorizedAccessException or InvalidOperationException)
        {
            throw new IOException(T("Spojení s gravírkou je přerušené."), e);
        }
        // Zápis končí uložením do bufferu; počká se na linku, aby postup nahrávání i zastavení odpovídaly skutečnosti.
        await Task.Delay(TimeSpan.FromSeconds(data.Length * 10 / 57600.0));
    }

    public async ValueTask DisposeAsync()
    {
        _konec = true;
        try { _port.Close(); }
        catch (IOException) { }
        await Task.Run(() => _cteni.Join(1000));
        _port.Dispose();
    }

    // Ovladač CH340 asynchronní čtení ruší (chyba 995), proto se port pravidelně kontroluje.
    private void Cti()
    {
        try
        {
            while (!_konec)
            {
                var pocet = _port.BytesToRead;
                if (pocet == 0) { Thread.Sleep(10); continue; }
                var data = new byte[pocet];
                var n = _port.Read(data, 0, pocet);
                DataPrijata?.Invoke(data[..n]);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or InvalidOperationException or UnauthorizedAccessException)
        {
            if (!_konec) SpojeniZtraceno?.Invoke(e);
        }
    }
}
