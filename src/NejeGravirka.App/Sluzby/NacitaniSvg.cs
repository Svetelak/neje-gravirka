using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Xml;
using System.Xml.Linq;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.App.Sluzby;

/// <summary>
/// Základní tvary ze souboru SVG: cesty, obdélníky, kruhy, elipsy, čáry, skupiny a transformace.
/// Text, obrázky, masky a přechody se nepřevádějí; přechod se nakreslí černě.
/// </summary>
public static partial class NacitaniSvg
{
    private const int MaxVnoreni = 40;
    /// <summary>Odkazy samy na sebe by jinak kreslení donekonečna větvily.</summary>
    private const int CenaOdkazu = 10;
    private static readonly HashSet<string> Preskocit = ["defs", "symbol", "clipPath", "mask", "pattern", "marker", "linearGradient", "radialGradient", "metadata", "title", "desc", "style"];

    private sealed record Styl(string Vypln, string Cara, double Tloustka, FillRule Pravidlo, string Barva);

    [GeneratedRegex(@"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?")] private static partial Regex Cislo();
    [GeneratedRegex(@"(\w+)\s*\(([^)]*)\)")] private static partial Regex Transformace();
    [GeneratedRegex(@"\.([\w-]+)\s*(?:,\s*\.([\w-]+)\s*)*\{([^}]*)\}")] private static partial Regex Trida();

    public static DrawingGroup ZeSouboru(string cesta)
    {
        // Cizí soubor nesmí při načítání sahat na jiné soubory ani na síť.
        using var ctecka = XmlReader.Create(cesta, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
        var koren = XDocument.Load(ctecka).Root;
        if (koren?.Name.LocalName != "svg") throw new FormatException(T("Soubor není SVG."));

        var tridy = new Dictionary<string, Dictionary<string, string>>();
        foreach (var css in koren.Descendants().Where(e => e.Name.LocalName == "style"))
            foreach (Match m in Trida().Matches(css.Value))
            {
                var vlastnosti = Deklarace(m.Groups[3].Value);
                foreach (var nazev in m.Groups[2].Captures.Select(c => c.Value).Prepend(m.Groups[1].Value))
                {
                    if (!tridy.TryGetValue(nazev, out var t)) tridy[nazev] = t = [];
                    foreach (var (k, h) in vlastnosti) t[k] = h;
                }
            }

        var kresba = new DrawingGroup();
        using (var dc = kresba.Open()) Kresli(koren, dc, new("black", "none", 1, FillRule.Nonzero, "black"), koren, tridy, 0);
        if (kresba.Bounds.IsEmpty || kresba.Bounds.Width <= 0 && kresba.Bounds.Height <= 0)
            throw new FormatException(T("V SVG není žádný tvar, který umím nakreslit. Text převeď v editoru na křivky."));
        return kresba;
    }

    private static void Kresli(XElement prvek, DrawingContext dc, Styl zdedeny, XElement koren, Dictionary<string, Dictionary<string, string>> tridy, int uroven)
    {
        var nazev = prvek.Name.LocalName;
        if (uroven > MaxVnoreni || uroven > 0 && Preskocit.Contains(nazev)) return;

        var css = new Dictionary<string, string>();
        foreach (var t in ((string?)prvek.Attribute("class") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (tridy.TryGetValue(t, out var v)) foreach (var (k, h) in v) css[k] = h;
        foreach (var (k, h) in Deklarace((string?)prvek.Attribute("style") ?? "")) css[k] = h;
        string? Hodnota(string k) => css.TryGetValue(k, out var h) ? h : (string?)prvek.Attribute(k);

        if (Hodnota("display") == "none" || Hodnota("visibility") == "hidden") return;
        var styl = new Styl(Dedit(Hodnota("fill"), zdedeny.Vypln), Dedit(Hodnota("stroke"), zdedeny.Cara),
            Hodnota("stroke-width") is { } sw && Prvni(sw) is { } tl ? tl : zdedeny.Tloustka,
            Hodnota("fill-rule") switch { "evenodd" => FillRule.EvenOdd, "nonzero" => FillRule.Nonzero, _ => zdedeny.Pravidlo },
            Dedit(Hodnota("color"), zdedeny.Barva));

        dc.PushTransform(new MatrixTransform(Matice((string?)prvek.Attribute("transform"))));
        double A(string k) => Prvni((string?)prvek.Attribute(k)) ?? 0;
        switch (nazev)
        {
            case "svg" or "g" or "a" or "switch":
                foreach (var potomek in prvek.Elements()) Kresli(potomek, dc, styl, koren, tridy, uroven + 1);
                break;
            case "use":
                var odkaz = prvek.Attributes().FirstOrDefault(a => a.Name.LocalName == "href")?.Value.TrimStart('#');
                if (odkaz is null || koren.Descendants().FirstOrDefault(e => (string?)e.Attribute("id") == odkaz) is not { } cil) break;
                dc.PushTransform(new TranslateTransform(A("x"), A("y")));
                // Symbol se sám nekreslí, přes odkaz ano.
                foreach (var e in cil.Name.LocalName == "symbol" ? cil.Elements() : [cil]) Kresli(e, dc, styl, koren, tridy, uroven + CenaOdkazu);
                dc.Pop();
                break;
            case "path" when prvek.Attribute("d") is { } d:
                Tvar(dc, styl, Cesta(d.Value, styl.Pravidlo));
                break;
            case "rect" when A("width") > 0 && A("height") > 0:
                double rx = prvek.Attribute("rx") is null ? A("ry") : A("rx"), ry = prvek.Attribute("ry") is null ? A("rx") : A("ry");
                Tvar(dc, styl, new RectangleGeometry(new Rect(A("x"), A("y"), A("width"), A("height")), rx, ry));
                break;
            case "circle" when A("r") > 0:
                Tvar(dc, styl, new EllipseGeometry(new Point(A("cx"), A("cy")), A("r"), A("r")));
                break;
            case "ellipse" when A("rx") > 0 && A("ry") > 0:
                Tvar(dc, styl, new EllipseGeometry(new Point(A("cx"), A("cy")), A("rx"), A("ry")));
                break;
            case "line":
                Tvar(dc, styl, new LineGeometry(new Point(A("x1"), A("y1")), new Point(A("x2"), A("y2"))));
                break;
            case "polyline" or "polygon":
                var c = Cisla((string?)prvek.Attribute("points"));
                if (c.Count < 4) break;
                var body = Enumerable.Range(0, c.Count / 2).Select(i => new Point(c[2 * i], c[2 * i + 1])).ToList();
                Tvar(dc, styl, new PathGeometry([new PathFigure(body[0], [new PolyLineSegment(body.Skip(1), true)], nazev == "polygon")], styl.Pravidlo, null));
                break;
        }
        dc.Pop();
    }

    private static void Tvar(DrawingContext dc, Styl styl, Geometry tvar)
    {
        var pero = Stetec(styl.Cara, styl.Barva) is { } b && styl.Tloustka > 0 ? new Pen(b, styl.Tloustka) : null;
        dc.DrawGeometry(tvar is LineGeometry ? null : Stetec(styl.Vypln, styl.Barva), pero, tvar);
    }

    /// <summary>WPF nezná zhuštěné příznaky oblouku („a1 1 0 01.5.5“), proto se zápis napřed rozdělí.</summary>
    private static Geometry Cesta(string d, FillRule pravidlo)
    {
        var s = new System.Text.StringBuilder();
        for (var i = 0; i < d.Length;)
        {
            var p = d[i++];
            if (!char.IsLetter(p)) continue;
            s.Append(p).Append(' ');
            var vOblouku = char.ToLowerInvariant(p) == 'a';
            for (var n = 0; i < d.Length; n++)
            {
                while (i < d.Length && (char.IsWhiteSpace(d[i]) || d[i] == ',')) i++;
                if (i >= d.Length) break;
                if (vOblouku && n % 7 is (3 or 4) && d[i] is ('0' or '1'))
                {
                    s.Append(d[i++]).Append(' ');
                    continue;
                }
                var m = Cislo().Match(d, i);
                if (!m.Success || m.Index != i) break;
                s.Append(m.Value).Append(' ');
                i += m.Length;
            }
        }
        var tvar = PathGeometry.CreateFromGeometry(Geometry.Parse(s.ToString()));
        tvar.FillRule = pravidlo;
        return tvar;
    }

    private static Matrix Matice(string? zapis)
    {
        var vysledek = Matrix.Identity;
        foreach (Match m in Transformace().Matches(zapis ?? ""))
        {
            var c = Cisla(m.Groups[2].Value);
            double P(int i, double vychozi = 0) => i < c.Count ? c[i] : vychozi;
            var t = Matrix.Identity;
            switch (m.Groups[1].Value)
            {
                case "matrix" when c.Count == 6: t = new(c[0], c[1], c[2], c[3], c[4], c[5]); break;
                case "translate": t.Translate(P(0), P(1)); break;
                case "scale": t.Scale(P(0, 1), P(1, P(0, 1))); break;
                case "rotate": t.RotateAt(P(0), P(1), P(2)); break;
                case "skewX": t.Skew(P(0), 0); break;
                case "skewY": t.Skew(0, P(0)); break;
            }
            vysledek = Matrix.Multiply(t, vysledek);
        }
        return vysledek;
    }

    private static Brush? Stetec(string barva, string aktualni)
    {
        if (barva == "currentColor") barva = aktualni;
        if (barva is "none" or "transparent") return null;
        if (barva.StartsWith("rgb", StringComparison.Ordinal) && Cisla(barva) is { Count: >= 3 } c)
        {
            var k = barva.Contains('%') ? 2.55 : 1;
            byte B(int i) => (byte)Math.Clamp(c[i] * k, 0, 255);
            return new SolidColorBrush(Color.FromRgb(B(0), B(1), B(2)));
        }
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(barva)); }
        catch (FormatException) { return Brushes.Black; }
    }

    private static Dictionary<string, string> Deklarace(string css)
    {
        var v = new Dictionary<string, string>();
        foreach (var d in css.Split(';'))
            if (d.IndexOf(':') is > 0 and var i) v[d[..i].Trim()] = d[(i + 1)..].Replace("!important", "").Trim();
        return v;
    }

    private static string Dedit(string? hodnota, string zdedena) => string.IsNullOrWhiteSpace(hodnota) || hodnota == "inherit" ? zdedena : hodnota.Trim();
    private static List<double> Cisla(string? text) => [.. Cislo().Matches(text ?? "").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture))];
    private static double? Prvni(string? text) => Cisla(text) is [var prvni, ..] ? prvni : null;
}
