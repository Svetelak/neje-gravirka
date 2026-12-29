using System.Buffers.Binary;

namespace NejeGravirka.Jadro.Protokol;

/// <summary>Zpráva od gravírky.</summary>
public abstract record ZpravaKz
{
    public static ZpravaKz Precti(byte[] r)
    {
        int U16(int i) => BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(i));
        return (r[3], r.Length) switch
        {
            (0x01, >= 35) => new InfoZarizeni(r[5], r[7], U16(8), U16(10), r[16],
                BinaryPrimitives.ReadInt32BigEndian(r.AsSpan(22)), MaTeplotu: r[29] == 'Y', MaVykon: r[30] == 'Y'),
            (0x02, >= 16) => new StavZarizeni(r[6]),
            (0x03, >= 9) => new PlatneParametry(r[5], r[6], r[7]),
            (0x04, >= 8) => new PrijemUlohy(r[5], r[6]),
            (0x0B, >= 7) => new Telemetrie(r[5]),
            (0x0C, >= 7) => new UdalostZarizeni(r[5]),
            (0x0D, 14) when r[4] == 0x02 && r[5] == 0x25 => new PrubehPaleni(r[6], U16(7), U16(9), U16(11)),
            _ => new NeznamaZprava(Convert.ToHexString(r))
        };
    }
}

public sealed record InfoZarizeni(int Model, int Firmware, int Sirka, int Vyska, int MikronuNaBod, int MaxRychlost,
    bool MaTeplotu, bool MaVykon) : ZpravaKz;

/// <param name="Kod">0 = v klidu, 2 = pozastaveno, jinak pracuje</param>
public sealed record StavZarizeni(int Kod) : ZpravaKz;

public sealed record PlatneParametry(int DobaMs, int Vykon, int Ukazovatko) : ZpravaKz;

/// <param name="Krok">2 = přijato, 3 = průběh příjmu v %, 4 = přenos dokončen</param>
public sealed record PrijemUlohy(int Krok, int Hodnota) : ZpravaKz;

public sealed record Telemetrie(int TeplotaC) : ZpravaKz;

/// <param name="Kod">1 = dokončeno, 2 a 3 = pozastaveno</param>
public sealed record UdalostZarizeni(int Kod) : ZpravaKz;

/// <summary>Poloha je relativní k levému hornímu rohu motivu.</summary>
public sealed record PrubehPaleni(int Procent, int Sekund, int X, int Y) : ZpravaKz;

public sealed record NeznamaZprava(string Hex) : ZpravaKz;
