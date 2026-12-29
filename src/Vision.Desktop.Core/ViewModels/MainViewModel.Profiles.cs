using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.Json;

using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Settings;
using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    private const int MaxProfiles = 20;
    private const int MaxProfileName = 40;

    private static readonly string[] ProfileKeys =
    [
        nameof(AppSettings.LastBackground),
        nameof(AppSettings.BlurStrength),
        nameof(AppSettings.PortraitBlur),
        nameof(AppSettings.WatermarkEnabled),
        nameof(AppSettings.WatermarkCorner),
        nameof(AppSettings.WatermarkSize),
        nameof(AppSettings.WatermarkOpacity),
        nameof(AppSettings.WatermarkImage),
        nameof(AppSettings.KeyColor),
        nameof(AppSettings.EdgeSmoothing),
        nameof(AppSettings.MaskFill),
        nameof(AppSettings.TeleportStyle),
        nameof(AppSettings.TeleportColor),
        nameof(AppSettings.TeleportColors),
        nameof(AppSettings.TeleportRandom),
        nameof(AppSettings.AutoAdjust),
        nameof(AppSettings.Brightness),
        nameof(AppSettings.Contrast),
        nameof(AppSettings.WhiteBalance),
        nameof(AppSettings.AutoFrame),
        nameof(AppSettings.Zoom),
        nameof(AppSettings.PanX),
        nameof(AppSettings.PanY),
        nameof(AppSettings.SkinSmoothing),
        nameof(AppSettings.LowLight),
        nameof(AppSettings.ColorFilter),
        nameof(AppSettings.ColorFilterStrength),
        nameof(AppSettings.PrivacyMode),
        nameof(AppSettings.BreakMessage),
    ];

    private static readonly PropertyInfo[] ProfileProperties =
        [.. ProfileKeys.Select(k => typeof(AppSettings).GetProperty(k)!)];

    public ObservableCollection<string> Profiles { get; } = [];

    public bool HasProfiles => Profiles.Count > 0;

    public string? SelectedProfile
    {
        get => Profiles.Contains(_settings.ActiveProfile ?? string.Empty) ? _settings.ActiveProfile : null;
        set
        {
            if (value is null) return;
            ApplyProfile(value);
        }
    }

    public string NewProfileName
    {
        get;
        set => SetProperty(ref field, value);
    } = string.Empty;

    private void LoadProfiles()
    {
        Profiles.Clear();
        foreach (var profile in _settings.Profiles.Where(p => !string.IsNullOrWhiteSpace(p.Name)))
            Profiles.Add(profile.Name);
        OnPropertyChanged(nameof(HasProfiles));
        OnPropertyChanged(nameof(SelectedProfile));
    }

    [RelayCommand]
    private void SaveProfile()
    {
        string name = NewProfileName.Trim();
        if (name.Length == 0)
            name = _settings.ActiveProfile ?? string.Empty;
        if (name.Length == 0) return;
        if (name.Length > MaxProfileName)
            name = name[..MaxProfileName];

        var existing = _settings.Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase));
        if (existing is null && _settings.Profiles.Count >= MaxProfiles)
        {
            Status = Loc.T("Profile.TooMany", MaxProfiles);
            return;
        }

        var profile = existing ?? new SettingsProfile { Name = name };
        profile.Values = Capture();
        if (existing is null)
            _settings.Profiles.Add(profile);
        _settings.ActiveProfile = profile.Name;
        _settings.Save();

        NewProfileName = string.Empty;
        LoadProfiles();
        Status = Loc.T("Profile.Saved", profile.Name);
    }

    [RelayCommand]
    private void DeleteProfile()
    {
        if (SelectedProfile is not { } name) return;
        _settings.Profiles.RemoveAll(p => p.Name == name);
        _settings.ActiveProfile = null;
        _settings.Save();
        LoadProfiles();
        Status = Loc.T("Profile.Deleted", name);
    }

    public bool ApplyProfile(string name)
    {
        var profile = _settings.Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase));
        if (profile is null) return false;

        for (int i = 0; i < ProfileKeys.Length; i++)
        {
            if (!profile.Values.TryGetValue(ProfileKeys[i], out var element)) continue;
            var property = ProfileProperties[i];
            try
            {
                property.SetValue(_settings, element.Deserialize(property.PropertyType));
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
            {
                AppLog.Warn($"Profile {profile.Name}: {property.Name} could not be read", ex);
            }
        }

        _settings.TeleportColors ??= new();
        if (string.IsNullOrEmpty(_settings.KeyColor))
            _settings.KeyColor = "green";
        _settings.ActiveProfile = profile.Name;
        _settings.Save();

        ApplyImageSettings();
        OnImageSettingsChanged();
        Backgrounds.ApplyFromSettings();
        TeleportStyles.ApplyFromSettings();
        _curtain.Reset();
        if (IsPrivacyOn)
            StartBreak();
        else
            _curtain.Mode = CurrentCurtainMode;

        OnPropertyChanged(nameof(SelectedProfile));
        Status = Loc.T("Profile.Applied", profile.Name);
        return true;
    }

    private Dictionary<string, JsonElement> Capture()
    {
        var values = new Dictionary<string, JsonElement>();
        foreach (var property in ProfileProperties)
            values[property.Name] = JsonSerializer.SerializeToElement(property.GetValue(_settings), property.PropertyType);
        return values;
    }

    private void OnImageSettingsChanged()
    {
        OnPropertyChanged(nameof(AutoAdjust));
        OnPropertyChanged(nameof(Brightness));
        OnPropertyChanged(nameof(Contrast));
        OnPropertyChanged(nameof(WhiteBalance));
        OnPropertyChanged(nameof(AutoFrame));
        OnPropertyChanged(nameof(IsManualFraming));
        OnPropertyChanged(nameof(Zoom));
        OnPropertyChanged(nameof(PanX));
        OnPropertyChanged(nameof(PanY));
        OnPropertyChanged(nameof(PrivacyModeIndex));
        OnPropertyChanged(nameof(IsCardMode));
        OnPropertyChanged(nameof(ShowBreakMessage));
        OnPropertyChanged(nameof(BreakMessage));
        OnLookChanged();
    }
}
