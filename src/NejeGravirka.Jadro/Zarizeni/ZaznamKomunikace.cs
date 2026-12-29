namespace NejeGravirka.Jadro.Zarizeni;

/// <summary>Záznam posledního a předposledního spojení s gravírkou, aby šla dohledat příčina potíží.</summary>
public sealed class ZaznamKomunikace : IDisposable
{
    private readonly Lock _zamek = new();
    private readonly StreamWriter _soubor;
    private bool _zavreno;

    public ZaznamKomunikace(string cesta)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(cesta)!);
        if (File.Exists(cesta)) File.Move(cesta, Path.ChangeExtension(cesta, ".predchozi.log"), true);
        _soubor = new StreamWriter(cesta) { AutoFlush = true };
    }

    public void Zapis(string radek)
    {
        lock (_zamek)
        {
            if (_zavreno) return;
            try { _soubor.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {radek}"); }
            catch (IOException) { _zavreno = true; } // plný disk nesmí přerušit řízení laseru
        }
    }

    public void Dispose()
    {
        lock (_zamek)
        {
            _zavreno = true;
            _soubor.Dispose();
        }
    }
}
