using System.ComponentModel;

namespace Vision.Mobile.Localization;

/// <summary>Źródło wiązań dla {loc:T}; po zmianie języka odświeża wszystkie teksty na ekranie.</summary>
public sealed class LocSource : INotifyPropertyChanged
{
    public static LocSource Instance { get; } = new();

    public string this[string key] => Loc.T(key);

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
