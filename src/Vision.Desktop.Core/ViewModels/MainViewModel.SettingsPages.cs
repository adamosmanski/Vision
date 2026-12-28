using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    public static readonly string[] SettingsPages = ["Profiles", "General", "Camera", "Privacy", "Hotkeys", "Integrations", "Transfer"];

    public string? SettingsPage
    {
        get;
        private set
        {
            if (!SetProperty(ref field, value)) return;
            OnPropertyChanged(nameof(IsSettingsMenu));
            OnPropertyChanged(nameof(IsSettingsPageOpen));
            OnPropertyChanged(nameof(SettingsTitle));
            OnPropertyChanged(nameof(IsSettingsProfiles));
            OnPropertyChanged(nameof(IsSettingsGeneral));
            OnPropertyChanged(nameof(IsSettingsCamera));
            OnPropertyChanged(nameof(IsSettingsPrivacy));
            OnPropertyChanged(nameof(IsSettingsHotkeys));
            OnPropertyChanged(nameof(IsSettingsIntegrations));
            OnPropertyChanged(nameof(IsSettingsTransfer));
        }
    }

    public bool IsSettingsMenu => SettingsPage is null;

    public bool IsSettingsPageOpen => SettingsPage is not null;

    public bool IsSettingsProfiles => SettingsPage == "Profiles";

    public bool IsSettingsGeneral => SettingsPage == "General";

    public bool IsSettingsCamera => SettingsPage == "Camera";

    public bool IsSettingsPrivacy => SettingsPage == "Privacy";

    public bool IsSettingsHotkeys => SettingsPage == "Hotkeys";

    public bool IsSettingsIntegrations => SettingsPage == "Integrations";

    public bool IsSettingsTransfer => SettingsPage == "Transfer";

    public string SettingsTitle => SettingsPage is { } page ? Loc.T("SettingsPage." + page) : Loc.T("Ui.Settings");

    [RelayCommand]
    private void OpenSettingsPage(string? page)
    {
        if (page is not null && Array.IndexOf(SettingsPages, page) >= 0)
            SettingsPage = page;
    }

    [RelayCommand]
    private void CloseSettingsPage() => SettingsPage = null;
}
