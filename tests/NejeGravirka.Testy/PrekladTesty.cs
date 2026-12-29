using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using NejeGravirka.Jadro;

namespace NejeGravirka.Testy;

public class PrekladTesty
{
    /// <summary>Text přidaný bez překladu by se v anglické verzi ukázal česky.</summary>
    [Fact]
    public void Kazdy_text_v_aplikaci_ma_preklad()
    {
        var klice = Zdrojaky().SelectMany(Klice).Distinct().ToList();
        Assert.True(klice.Count > 150, $"Nalezeno jen {klice.Count} textů.");
        Assert.Empty(klice.Except(Preklad.Slovnik.Keys));
        Assert.Empty(Preklad.Slovnik.Keys.Except(klice));
    }

    [Fact]
    public void Preklad_ma_stejne_hodnoty_jako_original()
    {
        static IEnumerable<string> Mista(string s) => Regex.Matches(s, @"\{\d+[^}]*\}").Select(m => m.Value).Order();
        Assert.Empty(Preklad.Slovnik.Where(p => !Mista(p.Key).SequenceEqual(Mista(p.Value))).Select(p => p.Key));
    }

    private static IEnumerable<string> Zdrojaky([CallerFilePath] string tenhle = "")
    {
        var src = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(tenhle)!, "..", "..", "src"));
        return Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs") || f.EndsWith(".xaml"))
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(c => c is "obj" or "bin") && !Path.GetFileName(f).StartsWith("Preklad"))
            .Select(File.ReadAllText);
    }

    private static IEnumerable<string> Klice(string kod) =>
        Regex.Matches(kod, @"\{o:Preklad '([^']*)'").Select(m => m.Groups[1].Value)
            .Concat(Regex.Matches(kod, @"\bT\(""([^""]*)""\)").Select(m => m.Groups[1].Value))
            // Názvy, které se překládají až při zobrazení.
            .Concat(Regex.Matches(kod, @"(?:\bnew\(|azevMotivu = )""([\p{Lu}\d][^""]*\p{L}{3,}[^""]*)""").Select(m => m.Groups[1].Value))
            .Concat(Regex.Matches(kod, @"\bF\(\$""([^""]*)""\)").Select(m => Format(m.Groups[1].Value)).Where(k => Regex.IsMatch(Regex.Replace(k, @"\{[^}]*\}|\bmm\b|\bms\b|\bmin\b|\\n", ""), @"\p{L}")));

    /// <summary>Z „Laser {x:0.0} mm“ udělá „Laser {0:0.0} mm“ jako překladač C#.</summary>
    private static string Format(string text)
    {
        var vysledek = new StringBuilder();
        for (int i = 0, poradi = 0; i < text.Length; i++)
        {
            vysledek.Append(text[i]);
            if (text[i] != '{') continue;
            var (zavorky, format) = (0, -1);
            while (text[++i] != '}')
            {
                if (text[i] is '(' or '[') zavorky++;
                if (text[i] is ')' or ']') zavorky--;
                if (text[i] == ':' && zavorky == 0 && format < 0) format = i;
            }
            vysledek.Append(poradi++).Append(format < 0 ? "" : text[format..i]).Append('}');
        }
        return vysledek.ToString();
    }
}
