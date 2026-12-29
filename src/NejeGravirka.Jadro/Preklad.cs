using System.Globalization;

namespace NejeGravirka.Jadro;

/// <summary>Texty aplikace. Klíčem je český text, chybějící překlad se proto ukáže česky.</summary>
public static partial class Preklad
{
    private static readonly CultureInfo AnglickaKultura = CultureInfo.GetCultureInfo("en-GB");

    public static bool Anglicky { get; set; }
    public static IReadOnlyDictionary<string, string> Slovnik => Anglictina;

    /// <summary>Pevný text.</summary>
    public static string T(string cesky) => Anglicky && Anglictina.TryGetValue(cesky, out var preklad) ? preklad : cesky;

    /// <summary>Text s hodnotami; klíčem je i s formáty, například „Laser {0:0.0}“.</summary>
    public static string F(FormattableString cesky) =>
        string.Format(Anglicky ? AnglickaKultura : CultureInfo.CurrentCulture, T(cesky.Format), cesky.GetArguments());
}
