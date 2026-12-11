using CommunityToolkit.Mvvm.ComponentModel;

namespace Vision.Mobile.Localization;

/// <summary>Element listy z nazwą, która odświeża się po zmianie języka.</summary>
public class LocalizedText : ObservableObject
{
    private readonly Func<string> _name;

    public LocalizedText(Func<string> name)
    {
        _name = name;
        Loc.LanguageChanged += () => OnPropertyChanged(nameof(Name));
    }

    public string Name => _name();

    public override string ToString() => Name;
}
