using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NejeGravirka.Jadro.Obraz;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.App.Sluzby;

/// <summary>Převádí soubory a text na zdrojový obraz ve stupních šedi.</summary>
public static class NacitaniObrazu
{
    private const int MaxRozmer = 1600;

    public static ObrazSedi ZeSouboru(string cesta)
    {
        if (Path.GetExtension(cesta).Equals(".svg", StringComparison.OrdinalIgnoreCase)) return Vykresli(NacitaniSvg.ZeSouboru(cesta));
        using var proud = File.OpenRead(cesta);
        var snimek = BitmapDecoder.Create(proud, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        var skupina = new TransformGroup();
        var meritko = Math.Min(1, (double)MaxRozmer / Math.Max(snimek.PixelWidth, snimek.PixelHeight));
        skupina.Children.Add(new ScaleTransform(meritko, meritko));
        skupina.Children.Add(new RotateTransform(UhelZExif(snimek)));
        return Preved(new TransformedBitmap(snimek, skupina));
    }

    public static ObrazSedi ZTextu(string text, FontFamily pismo, bool tucne, bool kurziva)
    {
        var rez = new Typeface(pismo, kurziva ? FontStyles.Italic : FontStyles.Normal,
            tucne ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
        var sazba = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, rez, 200, Brushes.Black, 1)
            { TextAlignment = TextAlignment.Center };
        var kresba = new DrawingGroup();
        kresba.Children.Add(new GeometryDrawing(Brushes.Black, null, sazba.BuildGeometry(new Point())));
        if (kresba.Bounds.IsEmpty) throw new InvalidOperationException(T("Text neobsahuje žádné viditelné znaky."));
        return Vykresli(kresba);
    }

    private static ObrazSedi Vykresli(DrawingGroup kresba)
    {
        var obrys = kresba.Bounds;
        var meritko = MaxRozmer / Math.Max(obrys.Width, obrys.Height);
        int sirka = Math.Max(1, (int)Math.Ceiling(obrys.Width * meritko)), vyska = Math.Max(1, (int)Math.Ceiling(obrys.Height * meritko));
        var vizual = new DrawingVisual();
        using (var dc = vizual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(meritko, meritko));
            dc.PushTransform(new TranslateTransform(-obrys.X, -obrys.Y));
            dc.DrawDrawing(kresba);
        }
        var cil = new RenderTargetBitmap(sirka, vyska, 96, 96, PixelFormats.Pbgra32);
        cil.Render(vizual);
        return Preved(cil);
    }

    private static ObrazSedi Preved(BitmapSource zdroj)
    {
        var bgra = new FormatConvertedBitmap(zdroj, PixelFormats.Bgra32, null, 0);
        int sirka = bgra.PixelWidth, vyska = bgra.PixelHeight;
        var data = new byte[sirka * vyska * 4];
        bgra.CopyPixels(data, sirka * 4, 0);
        var seda = new byte[sirka * vyska];
        for (var i = 0; i < seda.Length; i++)
        {
            var j = i * 4;
            var jas = 0.114 * data[j] + 0.587 * data[j + 1] + 0.299 * data[j + 2];
            // Průhledné pozadí se nemá pálit, proto se podkládá bílou.
            seda[i] = (byte)Math.Round(255 + (jas - 255) * data[j + 3] / 255.0);
        }
        return new ObrazSedi(sirka, vyska, seda);
    }

    private static double UhelZExif(BitmapFrame snimek)
    {
        const string dotaz = "System.Photo.Orientation";
        try
        {
            if (snimek.Metadata is BitmapMetadata m && m.ContainsQuery(dotaz) && m.GetQuery(dotaz) is ushort o)
                return o switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 };
        }
        catch (NotSupportedException) { }
        return 0;
    }
}
