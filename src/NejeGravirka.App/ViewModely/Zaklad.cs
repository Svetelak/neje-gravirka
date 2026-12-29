using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Data;
using System.Windows.Input;

namespace NejeGravirka.App.ViewModely;

public abstract class Zaklad : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Nastav<T>(ref T pole, T hodnota, [CallerMemberName] string? nazev = null)
    {
        if (EqualityComparer<T>.Default.Equals(pole, hodnota)) return false;
        pole = hodnota;
        Oznam(nazev);
        return true;
    }

    protected void Oznam([CallerMemberName] string? nazev = null) => PropertyChanged?.Invoke(this, new(nazev));
}

public sealed class Prikaz(Func<Task> akce, Func<bool>? lze = null) : ICommand
{
    public Prikaz(Action akce, Func<bool>? lze = null) : this(() => { akce(); return Task.CompletedTask; }, lze) { }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => lze?.Invoke() ?? true;
    public async void Execute(object? parameter) => await akce();
}

public sealed class Opak : IValueConverter
{
    public static Opak Instance { get; } = new();
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}
