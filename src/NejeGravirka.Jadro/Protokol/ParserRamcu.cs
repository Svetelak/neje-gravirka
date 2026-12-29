namespace NejeGravirka.Jadro.Protokol;

/// <summary>Skládá rámce FF AA délka … 55 z proudu bajtů; smetí mezi nimi přeskočí.</summary>
public sealed class ParserRamcu
{
    private const int MinDelka = 6;
    private const int MaxDelka = 64;
    private readonly List<byte> _data = [];

    public IReadOnlyList<byte[]> Pridej(ReadOnlySpan<byte> bajty)
    {
        _data.AddRange(bajty);
        var ramce = new List<byte[]>();
        var i = 0;
        while (_data.Count - i >= 3)
        {
            int delka = _data[i + 2];
            if (_data[i] != 0xFF || _data[i + 1] != 0xAA || delka is < MinDelka or > MaxDelka) { i++; continue; }
            if (_data.Count - i < delka) break;
            if (_data[i + delka - 1] != 0x55) { i++; continue; }
            ramce.Add(_data.GetRange(i, delka).ToArray());
            i += delka;
        }
        _data.RemoveRange(0, i);
        return ramce;
    }
}
