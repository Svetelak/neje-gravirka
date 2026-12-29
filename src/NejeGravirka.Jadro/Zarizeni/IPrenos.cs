namespace NejeGravirka.Jadro.Zarizeni;

/// <summary>Přenos bajtů mezi aplikací a gravírkou (simulátor nebo sériový port).</summary>
public interface IPrenos : IAsyncDisposable
{
    /// <summary>Volá se z libovolného vlákna.</summary>
    event Action<byte[]>? DataPrijata;

    /// <summary>Zařízení se odpojilo nebo čtení selhalo.</summary>
    event Action<Exception>? SpojeniZtraceno;

    Task ZapisAsync(ReadOnlyMemory<byte> data);
}
