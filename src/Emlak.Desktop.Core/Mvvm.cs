using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Emlak.Desktop.Core;

/// <summary>Kütüphanesiz minimal MVVM tabanı (INotifyPropertyChanged).</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Ata<T>(ref T alan, T deger, [CallerMemberName] string? ad = null)
    {
        if (EqualityComparer<T>.Default.Equals(alan, deger)) return false;
        alan = deger;
        OnPropertyChanged(ad);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? ad = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(ad));
}

public sealed class RelayCommand : ICommand
{
    private readonly Action _calistir;
    private readonly Func<bool>? _yapilabilir;
    public RelayCommand(Action calistir, Func<bool>? yapilabilir = null) { _calistir = calistir; _yapilabilir = yapilabilir; }
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => _yapilabilir?.Invoke() ?? true;
    public void Execute(object? parameter) => _calistir();
    public void YenidenDegerlendir() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>Asenkron komut; çalışırken tekrar çalıştırılamaz. Testlerde <see cref="CalistirAsync"/> beklenebilir.</summary>
public sealed class AsyncCommand : ICommand
{
    private readonly Func<Task> _calistir;
    private readonly Func<bool>? _yapilabilir;
    private bool _calisiyor;

    public AsyncCommand(Func<Task> calistir, Func<bool>? yapilabilir = null) { _calistir = calistir; _yapilabilir = yapilabilir; }

    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => !_calisiyor && (_yapilabilir?.Invoke() ?? true);

    public async void Execute(object? parameter) => await CalistirAsync();

    public async Task CalistirAsync()
    {
        if (!CanExecute(null)) return;
        _calisiyor = true;
        YenidenDegerlendir();
        try { await _calistir(); }
        finally { _calisiyor = false; YenidenDegerlendir(); }
    }

    public void YenidenDegerlendir() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
