using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.Jadro.Prace;

public sealed record Material(string Nazev, int DobaMs, int Vykon)
{
    /// <summary>Přeložený jen u základních materiálů; ukládá se vždy <see cref="Nazev"/>.</summary>
    [JsonIgnore] public string Zobrazeni => T(Nazev);
}

/// <summary>Vlastní materiály uživatele v souboru JSON.</summary>
public sealed class UlozisteMaterialu(string cesta)
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public IReadOnlyList<Material> Nacti()
    {
        if (!File.Exists(cesta)) return [];
        try
        {
            return [.. (JsonSerializer.Deserialize<List<Material>>(File.ReadAllText(cesta)) ?? [])
                .Where(m => !string.IsNullOrWhiteSpace(m.Nazev) && m.DobaMs is >= 1 and <= 100 && m.Vykon is >= 1 and <= 100)];
        }
        catch (JsonException e)
        {
            // Poškozený soubor se odloží, aby ho další uložení nepřepsalo.
            File.Copy(cesta, cesta + ".poskozeny", true);
            throw new IOException(F($"Soubor s materiály je poškozený, kopie je v {cesta}.poskozeny."), e);
        }
    }

    public void Uloz(IEnumerable<Material> materialy)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(cesta)!);
        var docasny = cesta + ".tmp";
        File.WriteAllText(docasny, JsonSerializer.Serialize(materialy, Format));
        File.Move(docasny, cesta, true);
    }
}
