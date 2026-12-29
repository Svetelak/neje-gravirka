namespace NejeGravirka.Jadro.Prace;

/// <summary>Malé písmo 5×7 pro popisky, nezávislé na písmech ve Windows.</summary>
internal static class Cislice
{
    private const int Sirka = 5, Vyska = 7, Mezera = 1;

    private const string Poradi = "0123456789%ms";

    private static readonly string[] Znaky =
    [
        "01110100011001110101110011000101110", "00100011000010000100001000010001110",
        "01110100010000100010001000100011111", "11111000100010000010000011000101110",
        "00010001100101010010111110001000010", "11111100001111000001000011000101110",
        "00110010001000011110100011000101110", "11111000010001000100010000100001000",
        "01110100011000101110100011000101110", "01110100011000101111000010001001100",
        "11000110010001000100010001001100011", "00000000001101010101101011010110101",
        "00000000000111110000011100000111110"
    ];

    public static int SirkaTextu(string text, int meritko) => (text.Length * (Sirka + Mezera) - Mezera) * meritko;
    public static int VyskaTextu(int meritko) => Vyska * meritko;

    public static void Napis(bool[] body, int sirkaObrazu, int x, int y, string text, int meritko)
    {
        foreach (var znak in text)
        {
            for (var i = 0; i < Sirka * Vyska; i++)
            {
                if (Znaky[Poradi.IndexOf(znak)][i] != '1') continue;
                for (var dy = 0; dy < meritko; dy++)
                    for (var dx = 0; dx < meritko; dx++)
                        body[(y + i / Sirka * meritko + dy) * sirkaObrazu + x + i % Sirka * meritko + dx] = true;
            }
            x += (Sirka + Mezera) * meritko;
        }
    }
}
