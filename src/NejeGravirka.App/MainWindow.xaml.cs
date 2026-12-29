using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using NejeGravirka.App.ViewModely;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.App;

public partial class MainWindow : Window
{
    private readonly HlavniViewModel _vm;
    private bool _lzeZavrit;

    public MainWindow() : this(null) { }

    /// <param name="slozkaDat">null = složka uživatele; jinam se ukládá při zkouškách.</param>
    public MainWindow(string? slozkaDat)
    {
        _vm = new(slozkaDat);
        InitializeComponent();
        DataContext = _vm;
        Plocha.ZmenaSirky += sirka => _vm.Sirka = sirka;
        Plocha.OrezVybran += _vm.Orizni;
        Plocha.KliknutoNaMotiv += _vm.VyberPolicko;
        Plocha.ZnackaPresunuta += _vm.NastavZnacku;
        PreviewKeyDown += PriKlavese;
        Loaded += async (_, _) => await _vm.PripojAsync();
        CompositionTarget.Rendering += PriSnimku;
    }

    private void PriSnimku(object? sender, EventArgs e)
    {
        if (!_vm.Snimek()) return;
        if (_vm.Hotovo < 0) Plocha.InvalidateVisual();
        else Plocha.Animuj();
    }

    /// <summary>Při zaměřování jezdí šipky se značkou: 0,5 mm, s Shift 5 mm, s Ctrl po jednom bodu.</summary>
    private void PriKlavese(object sender, KeyEventArgs e)
    {
        if (!_vm.Zamerovani || e.OriginalSource is TextBox) return;
        var krok = Keyboard.Modifiers switch { ModifierKeys.Shift => 67, ModifierKeys.Control => 1, _ => 7 };
        switch (e.Key)
        {
            case Key.Left: _vm.PosunZnacku(-krok, 0); break;
            case Key.Right: _vm.PosunZnacku(krok, 0); break;
            case Key.Up: _vm.PosunZnacku(0, -krok); break;
            case Key.Down: _vm.PosunZnacku(0, krok); break;
            case Key.Escape: _vm.ZrusitZamerovaniPrikaz.Execute(null); break;
            default: return;
        }
        e.Handled = true;
    }

    private void PriRozbaleniZarizeni(object sender, EventArgs e) => _vm.ObnovZarizeni();

    private void PriOtevreni(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = T("Vyber obrázek"),
            Filter = T("Obrázky") + "|*.svg;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp|" + T("Všechny soubory") + "|*.*"
        };
        if (dialog.ShowDialog(this) == true) _vm.OtevriSoubor(dialog.FileName);
    }

    private void PriTazeni(object sender, DragEventArgs e)
    {
        e.Effects = _vm.LzeUpravovat && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void PriPusteni(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } soubory) _vm.OtevriSoubor(soubory[0]);
    }

    /// <summary>Gravírka pálí i bez počítače, proto se před zavřením okna práce zastaví.</summary>
    private async void PriZavirani(object? sender, CancelEventArgs e)
    {
        if (_lzeZavrit) return;
        e.Cancel = true;
        CompositionTarget.Rendering -= PriSnimku;
        try { await _vm.DisposeAsync(); }
        finally
        {
            _lzeZavrit = true;
            _ = Dispatcher.BeginInvoke(Close);
        }
    }
}
