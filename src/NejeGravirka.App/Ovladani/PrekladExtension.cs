using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;
using NejeGravirka.App.ViewModely;
using NejeGravirka.Jadro;

namespace NejeGravirka.App.Ovladani;

/// <summary>Zvolený jazyk; přepnutí hned překreslí všechny texty z XAML.</summary>
public sealed class Jazyk : Zaklad
{
    public static Jazyk Instance { get; } = new();

    public bool Anglicky
    {
        get => Preklad.Anglicky;
        set
        {
            Preklad.Anglicky = value;
            Oznam();
        }
    }
}

/// <summary>Přeložený text v XAML, volitelně s hodnotou: {o:Preklad 'Výkon {0} %', Hodnota=Vykon}</summary>
public sealed class PrekladExtension(string text) : MarkupExtension, IMultiValueConverter
{
    /// <summary>Cesta k vlastnosti, která se dosadí za {0}.</summary>
    public string? Hodnota { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var vazba = new MultiBinding { Converter = this, Mode = BindingMode.OneWay };
        vazba.Bindings.Add(new Binding(nameof(Jazyk.Anglicky)) { Source = Jazyk.Instance });
        if (Hodnota is not null) vazba.Bindings.Add(new Binding(Hodnota));
        return vazba.ProvideValue(serviceProvider);
    }

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.Length > 1 ? string.Format(culture, Preklad.T(text), values[1]) : Preklad.T(text);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
