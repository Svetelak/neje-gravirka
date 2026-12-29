using System.Buffers.Binary;
using NejeGravirka.Jadro.Obraz;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.Jadro.Protokol;

/// <summary>Příkazy pro řadu KZ (rámce FF AA … 55). Zdroje a míra ověření viz docs/PROTOKOL.md.</summary>
public static class PrikazyKz
{
    public const int VelikostPlochy = 490;
    public const double MmNaBod = 0.075;

    public static readonly byte[] Navazani = [0xFF, 0x09, 0x5A, 0xA5];
    public static readonly byte[] Identifikace = [0xFF, 0xAA, 0x08, 0x01, 0x01, 0x5A, 0xA5, 0x55];
    public static readonly byte[] Pozastavit = [0xFF, 0xAA, 0x08, 0x02, 0x01, 0x01, 0x00, 0x55];
    public static readonly byte[] Pokracovat = [0xFF, 0xAA, 0x08, 0x02, 0x01, 0x01, 0x01, 0x55];
    public static readonly byte[] Zastavit = [0xFF, 0xAA, 0x08, 0x02, 0x01, 0x01, 0x02, 0x55];
    public static readonly byte[] KonecObrysu = [0xFF, 0xAA, 0x10, 0x05, 0x01, 0x50, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x55];

    public static byte[] Parametry(ParametryPaleni p)
    {
        p.Over();
        return [0xFF, 0xAA, 0x0B, 0x03, 0x01, (byte)p.DobaMs, (byte)p.Vykon, (byte)p.Ukazovatko, 0, 0, 0x55];
    }

    public static byte[] Obrys(int x, int y, int sirka, int vyska)
    {
        OverUmisteni(x, y, sirka, vyska);
        var r = new byte[] { 0xFF, 0xAA, 0x10, 0x05, 0x01, 0x50, 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0x55 };
        ZapisRozmery(r.AsSpan(7), x, y, sirka, vyska);
        return r;
    }

    /// <summary>Hlava přejede na bod a zůstane stát; svítí jen klidové ukazovátko, nepálí se.</summary>
    public static byte[] Bod(int x, int y)
    {
        OverUmisteni(x, y, 1, 1);
        var r = new byte[] { 0xFF, 0xAA, 0x10, 0x05, 0x01, 0x50, 0x01, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0x55 };
        BinaryPrimitives.WriteUInt16BigEndian(r.AsSpan(7), (ushort)x);
        BinaryPrimitives.WriteUInt16BigEndian(r.AsSpan(9), (ushort)y);
        return r;
    }

    /// <summary>Po této hlavičce následují data obrazu a gravírka začne sama pálit!</summary>
    public static byte[] HlavickaUlohy(int x, int y, BitmapaPaleni bitmapa)
    {
        OverUmisteni(x, y, bitmapa.Sirka, bitmapa.Vyska);
        var r = new byte[22];
        r[0] = 0xFF; r[1] = 0xAA; r[2] = 0x16; r[3] = 0x04; r[4] = 0x02; r[5] = 0x01; r[6] = 0x50; r[21] = 0x55;
        ZapisRozmery(r.AsSpan(7), x, y, bitmapa.BajtuNaRadek * 8, bitmapa.Vyska);
        BinaryPrimitives.WriteInt32BigEndian(r.AsSpan(15), bitmapa.BajtuNaRadek * bitmapa.Vyska);
        BinaryPrimitives.WriteUInt16BigEndian(r.AsSpan(19), (ushort)bitmapa.Sirka);
        return r;
    }

    private static void ZapisRozmery(Span<byte> cil, int x, int y, int sirka, int vyska)
    {
        BinaryPrimitives.WriteUInt16BigEndian(cil, (ushort)x);
        BinaryPrimitives.WriteUInt16BigEndian(cil[2..], (ushort)y);
        BinaryPrimitives.WriteUInt16BigEndian(cil[4..], (ushort)sirka);
        BinaryPrimitives.WriteUInt16BigEndian(cil[6..], (ushort)vyska);
    }

    private static void OverUmisteni(int x, int y, int sirka, int vyska)
    {
        if (x < 0 || y < 0 || sirka < 1 || vyska < 1 || x + sirka > VelikostPlochy || y + vyska > VelikostPlochy)
            throw new ArgumentException(F($"Motiv {sirka}×{vyska} na pozici {x},{y} přesahuje plochu {VelikostPlochy}×{VelikostPlochy}."));
    }
}

/// <param name="DobaMs">Doba pálení bodu 1–100 ms</param>
/// <param name="Vykon">Výkon laseru 1–100 %</param>
/// <param name="Ukazovatko">Jas ukazovátka v klidu 1–10</param>
public sealed record ParametryPaleni(int DobaMs, int Vykon, int Ukazovatko = 2)
{
    /// <summary>Nad 600 (např. 60 % a 10 ms) se na dřevě pálí víc než dvakrát silněji, než zatím stačilo.</summary>
    public bool JeSilne => Vykon * DobaMs > 600;

    public void Over()
    {
        if (DobaMs is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(DobaMs), T("Doba pálení musí být 1–100 ms."));
        if (Vykon is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(Vykon), T("Výkon musí být 1–100 %."));
        if (Ukazovatko is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(Ukazovatko), "Jas ukazovátka musí být 1–10.");
    }
}
