using System.Text.Encodings.Web;
using System.Text.Json;

namespace NejeGravirka.Jadro.Prace;

/// <summary>Jedna hodnota uložená v souboru JSON.</summary>
public sealed class SouborJson<T>(string cesta) where T : class
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <returns>null, když soubor není nebo je poškozený; poškozený se odloží stranou.</returns>
    public T? Nacti()
    {
        if (!File.Exists(cesta)) return null;
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(cesta)); }
        catch (JsonException)
        {
            File.Copy(cesta, cesta + ".poskozeny", true);
            return null;
        }
    }

    public void Uloz(T hodnota)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(cesta)!);
        var docasny = cesta + ".tmp";
        File.WriteAllText(docasny, JsonSerializer.Serialize(hodnota, Format));
        File.Move(docasny, cesta, true);
    }
}
