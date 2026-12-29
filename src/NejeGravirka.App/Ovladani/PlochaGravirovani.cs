using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Prace;
using NejeGravirka.Jadro.Protokol;

namespace NejeGravirka.App.Ovladani;

/// <summary>Pracovní plocha: umístění motivu myší a živé vypalování se žhnoucí stopou.</summary>
public sealed class PlochaGravirovani : FrameworkElement
{
    private const int N = PrikazyKz.VelikostPlochy;
    private const double ChladnutiMs = 900;
    private const double Uchop = 9;

    private static readonly Brush Drevo = VytvorDrevo();
    private static readonly Pen Letokruh = Pero(Color.FromArgb(38, 96, 58, 22), 1.2);
    private static readonly Pen Mrizka = Pero(Color.FromArgb(34, 60, 32, 8), 1);
    private static readonly Pen Ramecek = Pero(Color.FromRgb(0x2F, 0x7D, 0xF6), 1.5);
    private static readonly Pen RamecekObrysu = Pero(Color.FromRgb(0x4C, 0xB8, 0xFF), 2.5);
    private static readonly Brush Material = Zmraz(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)));
    private static readonly Pen OkrajMaterialu = Pero(Color.FromRgb(0x1E, 0x8E, 0x4E), 2);
    private static readonly Brush Zakryti = Zmraz(new SolidColorBrush(Color.FromArgb(150, 0xD8, 0xAE, 0x78)));
    private static readonly Brush Vynechane = Zmraz(new SolidColorBrush(Color.FromArgb(150, 21, 24, 30)));
    private static readonly Pen Osa = Pero(Color.FromArgb(70, 40, 90, 200), 1);
    private static readonly Brush Zar = Prechod((0, 255, 255, 255, 255), (0.12, 255, 190, 215, 255), (0.35, 120, 70, 120, 255), (1, 0, 40, 80, 255));
    private static readonly Brush Popisky = Zmraz(new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xB2)));

    private readonly WriteableBitmap _obraz = new(N, N, 96, 96, PixelFormats.Pbgra32, null);
    private readonly int[] _body = new int[N * N];
    private readonly Queue<(int Bod, double Kdy)> _zhave = new();
    private readonly Stopwatch _hodiny = Stopwatch.StartNew();
    private int _vypaleno;
    private bool _zmenaVelikosti, _tahne, _posunuto;
    private Point _tahOd;
    private int _puvodniX, _puvodniY;

    public PlochaGravirovani()
    {
        ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    public static readonly DependencyProperty BitmapaProperty = Registruj<BitmapaPaleni?>(nameof(Bitmapa), null, true);
    public static readonly DependencyProperty PoradiBoduProperty = Registruj<int[]?>(nameof(PoradiBodu), null, true);
    public static readonly DependencyProperty PoziceXProperty = Registruj(nameof(PoziceX), 0, true);
    public static readonly DependencyProperty PoziceYProperty = Registruj(nameof(PoziceY), 0, true);
    public static readonly DependencyProperty HotovoProperty = Registruj(nameof(Hotovo), -1, false);
    public static readonly DependencyProperty LaserSvitiProperty = Registruj(nameof(LaserSviti), false, false);
    public static readonly DependencyProperty ObrysProperty = Registruj(nameof(Obrys), false, false);

    public static readonly DependencyProperty VyberProperty = Registruj<Int32Rect?>(nameof(Vyber), null, false);

    public static readonly DependencyProperty ZnackaProperty = Registruj<Int32Rect?>(nameof(Znacka), null, false);
    public static readonly DependencyProperty MaterialProperty = Registruj<Int32Rect?>(nameof(ObrysMaterialu), null, false);

    public static readonly DependencyProperty VrstvyProperty = Registruj<IReadOnlyList<UmistenyMotiv>?>(nameof(Vrstvy), null, true);
    public static readonly DependencyProperty OdRadkuProperty = Registruj(nameof(OdRadku), 0, false);
    public static readonly DependencyProperty RezimOrezuProperty = Registruj(nameof(RezimOrezu), false, false);

    public BitmapaPaleni? Bitmapa { get => (BitmapaPaleni?)GetValue(BitmapaProperty); set => SetValue(BitmapaProperty, value); }
    public int[]? PoradiBodu { get => (int[]?)GetValue(PoradiBoduProperty); set => SetValue(PoradiBoduProperty, value); }
    public int PoziceX { get => (int)GetValue(PoziceXProperty); set => SetValue(PoziceXProperty, value); }
    public int PoziceY { get => (int)GetValue(PoziceYProperty); set => SetValue(PoziceYProperty, value); }

    /// <summary>Počet vypálených bodů; -1 = návrh, ve kterém lze motivem hýbat.</summary>
    public int Hotovo { get => (int)GetValue(HotovoProperty); set => SetValue(HotovoProperty, value); }
    public bool LaserSviti { get => (bool)GetValue(LaserSvitiProperty); set => SetValue(LaserSvitiProperty, value); }
    public bool Obrys { get => (bool)GetValue(ObrysProperty); set => SetValue(ObrysProperty, value); }

    /// <summary>Zvýrazněná část motivu v jeho bodech.</summary>
    public Int32Rect? Vyber { get => (Int32Rect?)GetValue(VyberProperty); set => SetValue(VyberProperty, value); }

    /// <summary>Světelná značka při zaměřování; motivem pak hýbat nelze.</summary>
    public Int32Rect? Znacka { get => (Int32Rect?)GetValue(ZnackaProperty); set => SetValue(ZnackaProperty, value); }
    public Int32Rect? ObrysMaterialu { get => (Int32Rect?)GetValue(MaterialProperty); set => SetValue(MaterialProperty, value); }

    /// <summary>Další motivy, které se vypálí spolu s hlavním; hýbat s nimi nelze.</summary>
    public IReadOnlyList<UmistenyMotiv>? Vrstvy { get => (IReadOnlyList<UmistenyMotiv>?)GetValue(VrstvyProperty); set => SetValue(VrstvyProperty, value); }

    /// <summary>První řádek motivu, který se bude pálit.</summary>
    public int OdRadku { get => (int)GetValue(OdRadkuProperty); set => SetValue(OdRadkuProperty, value); }

    /// <summary>Tažením se vybírá výřez místo posouvání.</summary>
    public bool RezimOrezu { get => (bool)GetValue(RezimOrezuProperty); set => SetValue(RezimOrezuProperty, value); }

    /// <summary>Vybraný výřez v bodech motivu.</summary>
    public event Action<Int32Rect>? OrezVybran;
    private Rect? _vyrez;

    /// <summary>Kliknutí nebo tažení při zaměřování; souřadnice v bodech plochy.</summary>
    public event Action<int, int>? ZnackaPresunuta;

    /// <summary>Kliknutí bez tažení; souřadnice v bodech motivu.</summary>
    public event Action<int, int>? KliknutoNaMotiv;

    /// <summary>Uživatel tažením za roh požaduje novou šířku v bodech.</summary>
    public event Action<int>? ZmenaSirky;

    private bool Navrh => Hotovo < 0;
    private double Strana => Math.Max(10, Math.Min(ActualWidth - 56, ActualHeight - 56));
    private Rect Plocha => new((ActualWidth - Strana) / 2 + 10, (ActualHeight - Strana) / 2 + 8, Strana, Strana);

    /// <summary>Volá se každý snímek během práce, aby stopa plynule chladla.</summary>
    public void Animuj()
    {
        if (Navrh || PoradiBodu is not { } poradi || Bitmapa is not { } b) return;
        var ted = _hodiny.Elapsed.TotalMilliseconds;
        var hotovo = Math.Min(Hotovo, poradi.Length);
        for (; _vypaleno < hotovo; _vypaleno++) _zhave.Enqueue((poradi[_vypaleno], ted));
        if (_zhave.Count > 0)
        {
            foreach (var (bod, kdy) in _zhave) Obarvi(b, bod, BarvaZaru((ted - kdy) / ChladnutiMs));
            while (_zhave.TryPeek(out var p) && ted - p.Kdy >= ChladnutiMs) _zhave.Dequeue();
            ZapisObraz();
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var plocha = Plocha;
        var k = plocha.Width / N;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        dc.DrawRoundedRectangle(Drevo, null, Rect.Inflate(plocha, 8, 8), 8, 8);
        KresliLetokruhy(dc, plocha);
        KresliMeritko(dc, plocha);
        if (ObrysMaterialu is { } m) dc.DrawRectangle(Material, OkrajMaterialu, NaPlochu(m));
        dc.PushOpacity(Znacka is null ? 1 : 0.3);
        dc.DrawImage(_obraz, plocha);
        dc.Pop();
        if (Znacka is { } z)
        {
            KresliZnacku(dc, plocha, NaPlochu(z));
            return;
        }

        if (Bitmapa is not { } b) return;
        var motiv = new Rect(plocha.X + PoziceX * k, plocha.Y + PoziceY * k, b.Sirka * k, b.Vyska * k);
        if (Navrh)
        {
            if (OdRadku > 0)
            {
                var hranice = motiv.Y + OdRadku * k;
                dc.DrawRectangle(Zakryti, null, new Rect(motiv.TopLeft, new Point(motiv.Right, hranice)));
                dc.DrawLine(RamecekObrysu, new(motiv.Left, hranice), new(motiv.Right, hranice));
            }
            dc.DrawRectangle(null, Obrys ? RamecekObrysu : Ramecek, motiv);
            if (RezimOrezu)
            {
                if (_vyrez is { } vyber)
                {
                    dc.DrawGeometry(Vynechane, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(motiv), new RectangleGeometry(vyber)));
                    dc.DrawRectangle(null, RamecekObrysu, vyber);
                }
                return;
            }
            if (Obrys) KresliBodObrysu(dc, motiv);
            dc.DrawEllipse(Brushes.White, Ramecek, motiv.BottomRight, 5.5, 5.5);
        }
        else if (LaserSviti && PoradiBodu is { Length: > 0 } poradi)
        {
            var bod = poradi[Math.Clamp(Hotovo - 1, 0, poradi.Length - 1)];
            var p = new Point(motiv.X + (bod % b.Sirka + 0.5) * k, motiv.Y + (bod / b.Sirka + 0.5) * k);
            dc.DrawLine(Osa, new(plocha.Left, p.Y), new(plocha.Right, p.Y));
            dc.DrawLine(Osa, new(p.X, plocha.Top), new(p.X, plocha.Bottom));
            var r = 24 + 4 * Math.Sin(_hodiny.Elapsed.TotalMilliseconds / 37);
            dc.DrawEllipse(Zar, null, p, r, r);
        }
        if (Vyber is { } v)
            dc.DrawRectangle(null, RamecekObrysu, Rect.Inflate(new Rect(motiv.X + v.X * k, motiv.Y + v.Y * k, v.Width * k, v.Height * k), 3, 3));
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (Znacka is not null)
        {
            _tahne = CaptureMouse();
            PosunZnacku(e.GetPosition(this));
            return;
        }
        if (Bitmapa is not { } b) return;
        _tahOd = e.GetPosition(this);
        var motiv = RamMotivu(b);
        if (RezimOrezu && Navrh)
        {
            _vyrez = null;
            _tahne = CaptureMouse();
            return;
        }
        _posunuto = false;
        _zmenaVelikosti = Navrh && (_tahOd - motiv.BottomRight).Length <= Uchop + 4;
        if (!_zmenaVelikosti && !motiv.Contains(_tahOd)) return;
        (_puvodniX, _puvodniY) = (PoziceX, PoziceY);
        _tahne = CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Znacka is not null)
        {
            Cursor = Cursors.Cross;
            if (_tahne) PosunZnacku(e.GetPosition(this));
            return;
        }
        if (Bitmapa is not { } b) return;
        var p = e.GetPosition(this);
        var motiv = RamMotivu(b);
        if (RezimOrezu && Navrh)
        {
            Cursor = Cursors.Cross;
            if (!_tahne) return;
            var vyrez = Rect.Intersect(new Rect(_tahOd, p), motiv);
            _vyrez = vyrez.IsEmpty ? null : vyrez;
            InvalidateVisual();
            return;
        }
        if (!_tahne)
        {
            Cursor = !Navrh ? null : (p - motiv.BottomRight).Length <= Uchop + 4 ? Cursors.SizeNWSE : motiv.Contains(p) ? Cursors.SizeAll : null;
            return;
        }
        _posunuto |= (p - _tahOd).Length > 3;
        if (!Navrh || !_posunuto) return;
        var k = Plocha.Width / N;
        if (_zmenaVelikosti)
        {
            // Řídí ta osa, kterou uživatel táhne dál; poměr stran se zachová.
            var sirka = Math.Max((p.X - motiv.X) / k, (p.Y - motiv.Y) / k * b.Sirka / b.Vyska);
            ZmenaSirky?.Invoke((int)Math.Round(sirka));
            return;
        }
        SetCurrentValue(PoziceXProperty, Math.Clamp(_puvodniX + (int)Math.Round((p.X - _tahOd.X) / k), 0, N - b.Sirka));
        SetCurrentValue(PoziceYProperty, Math.Clamp(_puvodniY + (int)Math.Round((p.Y - _tahOd.Y) / k), 0, N - b.Vyska));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (RezimOrezu && Navrh && _tahne)
        {
            ReleaseMouseCapture();
            if (_vyrez is not { } r || Bitmapa is not { } orezavana) return;
            _vyrez = null;
            var (ram, bod) = (RamMotivu(orezavana), Plocha.Width / N);
            int x = (int)Math.Round((r.X - ram.X) / bod), y = (int)Math.Round((r.Y - ram.Y) / bod);
            OrezVybran?.Invoke(new(x, y, Math.Clamp((int)Math.Round(r.Width / bod), 0, orezavana.Sirka - x), Math.Clamp((int)Math.Round(r.Height / bod), 0, orezavana.Vyska - y)));
            return;
        }
        var kliknuto = Znacka is null && _tahne && !_posunuto && !_zmenaVelikosti;
        ReleaseMouseCapture();
        if (!kliknuto || Bitmapa is not { } b) return;
        var k = Plocha.Width / N;
        var motiv = RamMotivu(b);
        KliknutoNaMotiv?.Invoke((int)((_tahOd.X - motiv.X) / k), (int)((_tahOd.Y - motiv.Y) / k));
    }

    protected override void OnLostMouseCapture(MouseEventArgs e) => _tahne = false;

    private void PosunZnacku(Point p)
    {
        var k = Plocha.Width / N;
        ZnackaPresunuta?.Invoke((int)Math.Round((p.X - Plocha.X) / k), (int)Math.Round((p.Y - Plocha.Y) / k));
    }

    private Rect NaPlochu(Int32Rect r)
    {
        var k = Plocha.Width / N;
        return new(Plocha.X + r.X * k, Plocha.Y + r.Y * k, r.Width * k, r.Height * k);
    }

    private void KresliZnacku(DrawingContext dc, Rect plocha, Rect znacka)
    {
        var s = new Point(znacka.X + znacka.Width / 2, znacka.Y + znacka.Height / 2);
        dc.DrawLine(Osa, new(plocha.Left, s.Y), new(plocha.Right, s.Y));
        dc.DrawLine(Osa, new(s.X, plocha.Top), new(s.X, plocha.Bottom));
        var r = 20 + 3 * Math.Sin(_hodiny.Elapsed.TotalMilliseconds / 120);
        dc.DrawEllipse(Zar, null, s, r, r);
        dc.DrawEllipse(Brushes.White, Ramecek, s, 3, 3);
    }

    private Rect RamMotivu(BitmapaPaleni b)
    {
        var k = Plocha.Width / N;
        return new(Plocha.X + PoziceX * k, Plocha.Y + PoziceY * k, b.Sirka * k, b.Vyska * k);
    }

    private void Prekresli()
    {
        Array.Clear(_body);
        _zhave.Clear();
        _vypaleno = Navrh ? 0 : Math.Max(0, Hotovo);
        foreach (var v in Vrstvy ?? [])
            for (var i = 0; i < v.Bitmapa.Body.Length; i++)
                if (v.Bitmapa.Body[i]) _body[(v.Y + i / v.Bitmapa.Sirka) * N + v.X + i % v.Bitmapa.Sirka] = Barva(170, 58, 30, 12);
        if (Bitmapa is { } b)
        {
            if (Navrh || PoradiBodu is not { } poradi)
            {
                for (var i = 0; i < b.Body.Length; i++)
                    if (b.Body[i]) Obarvi(b, i, Barva(235, 58, 30, 12));
            }
            else
            {
                // Body mimo plán už vypálila dřívější práce, na kterou se navazuje.
                for (var i = 0; i < b.Body.Length; i++)
                    if (b.Body[i]) Obarvi(b, i, Barva(245, 46, 23, 9));
                for (var i = _vypaleno; i < poradi.Length; i++) Obarvi(b, poradi[i], Barva(38, 58, 30, 12));
            }
        }
        ZapisObraz();
        InvalidateVisual();
    }

    private void Obarvi(BitmapaPaleni b, int bod, int barva)
    {
        int x = PoziceX + bod % b.Sirka, y = PoziceY + bod / b.Sirka;
        if (x < N && y < N) _body[y * N + x] = barva;
    }

    private void ZapisObraz() => _obraz.WritePixels(new Int32Rect(0, 0, N, N), _body, N * 4, 0);

    /// <summary>Bílá → žlutá → oranžová → rudá → zuhelnatělá.</summary>
    private static int BarvaZaru(double t)
    {
        ReadOnlySpan<(double T, int R, int G, int B)> zar =
            [(0, 255, 252, 225), (0.12, 255, 205, 80), (0.35, 255, 110, 20), (0.65, 150, 38, 12), (1, 46, 23, 9)];
        for (var i = 1; i < zar.Length; i++)
        {
            if (t >= zar[i].T) continue;
            var (a, z) = (zar[i - 1], zar[i]);
            var p = (t - a.T) / (z.T - a.T);
            int Mezi(int od, int po) => (int)(od + (po - od) * p);
            return Barva(252, Mezi(a.R, z.R), Mezi(a.G, z.G), Mezi(a.B, z.B));
        }
        return Barva(245, 46, 23, 9);
    }

    private static int Barva(int a, int r, int g, int b) => a << 24 | r * a / 255 << 16 | g * a / 255 << 8 | b * a / 255;

    private void KresliBodObrysu(DrawingContext dc, Rect m)
    {
        var draha = _hodiny.Elapsed.TotalSeconds * 260 % (2 * (m.Width + m.Height));
        Point p;
        if (draha < m.Width) p = new(m.Left + draha, m.Top);
        else if ((draha -= m.Width) < m.Height) p = new(m.Right, m.Top + draha);
        else if ((draha -= m.Height) < m.Width) p = new(m.Right - draha, m.Bottom);
        else p = new(m.Left, m.Bottom - (draha - m.Width));
        dc.DrawEllipse(Zar, null, p, 14, 14);
    }

    private static void KresliLetokruhy(DrawingContext dc, Rect p)
    {
        dc.PushClip(new RectangleGeometry(Rect.Inflate(p, 8, 8), 8, 8));
        for (var i = 0; i < 26; i++)
        {
            var y = p.Top + p.Height * (i + 0.5 + 0.35 * Math.Sin(i * 2.7)) / 26;
            var vlna = 5 + 7 * Math.Abs(Math.Sin(i * 1.3));
            var tvar = new StreamGeometry();
            using (var g = tvar.Open())
            {
                g.BeginFigure(new(p.Left - 10, y), false, false);
                g.BezierTo(new(p.Left + p.Width * 0.3, y - vlna), new(p.Left + p.Width * 0.6, y + vlna), new(p.Right + 10, y - vlna / 3), true, false);
            }
            dc.DrawGeometry(null, Letokruh, tvar);
        }
        dc.Pop();
    }

    private void KresliMeritko(DrawingContext dc, Rect p)
    {
        const double celkemMm = N * PrikazyKz.MmNaBod;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (var mm = 0; mm <= celkemMm; mm += 5)
        {
            var posun = p.Width * mm / celkemMm;
            dc.DrawLine(Mrizka, new(p.Left + posun, p.Top), new(p.Left + posun, p.Bottom));
            dc.DrawLine(Mrizka, new(p.Left, p.Top + posun), new(p.Right, p.Top + posun));
            if (mm % 10 != 0) continue;
            var t = new FormattedText(mm == 0 ? "0 mm" : $"{mm}", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, Popisky, dpi);
            dc.DrawText(t, new(p.Left + posun - (mm == 0 ? 0 : t.Width / 2), p.Top - 25));
            if (mm > 0) dc.DrawText(t, new(p.Left - 14 - t.Width, p.Top + posun - t.Height / 2));
        }
    }

    private static DependencyProperty Registruj<T>(string nazev, T vychozi, bool prekreslit) =>
        DependencyProperty.Register(nazev, typeof(T), typeof(PlochaGravirovani), new FrameworkPropertyMetadata(vychozi,
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, e) =>
            {
                // Hotovo překresluje celý obraz jen při přechodu mezi návrhem a prací, jinak stačí Animuj.
                var zmenaRezimu = nazev == nameof(Hotovo) && ((int)e.OldValue! < 0 || (int)e.NewValue! < 0);
                if (prekreslit || zmenaRezimu) ((PlochaGravirovani)d).Prekresli();
            }));

    private static Brush VytvorDrevo() => Zmraz(new LinearGradientBrush(
        [new(Color.FromRgb(0xE3, 0xBE, 0x8C), 0), new(Color.FromRgb(0xD8, 0xAE, 0x78), 0.45), new(Color.FromRgb(0xE0, 0xB9, 0x85), 0.7), new(Color.FromRgb(0xCF, 0xA2, 0x6B), 1)],
        new Point(0, 0), new Point(0.25, 1)));

    private static Brush Prechod(params (double T, byte A, byte R, byte G, byte B)[] barvy) =>
        Zmraz(new RadialGradientBrush([.. barvy.Select(b => new GradientStop(Color.FromArgb(b.A, b.R, b.G, b.B), b.T))]));

    private static Pen Pero(Color barva, double sirka) => Zmraz(new Pen(new SolidColorBrush(barva), sirka));

    private static T Zmraz<T>(T objekt) where T : Freezable
    {
        objekt.Freeze();
        return objekt;
    }
}
