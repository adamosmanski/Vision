using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    public int SkinSmoothing
    {
        get => _settings.SkinSmoothing;
        set => UpdateImageSetting(_settings.SkinSmoothing, Math.Clamp(value, 0, 100), v => _settings.SkinSmoothing = v);
    }

    public bool LowLight
    {
        get => _settings.LowLight;
        set => UpdateImageSetting(_settings.LowLight, value, v => _settings.LowLight = v);
    }

    public IReadOnlyList<string> ColorFilters => [.. ColorFilter.All.Select(k => Loc.T("Filter." + k))];

    public int ColorFilterIndex
    {
        get => Math.Clamp(_settings.ColorFilter, 0, ColorFilter.All.Length - 1);
        set
        {
            UpdateImageSetting(_settings.ColorFilter, Math.Clamp(value, 0, ColorFilter.All.Length - 1), v => _settings.ColorFilter = v);
            OnPropertyChanged(nameof(HasColorFilter));
        }
    }

    public bool HasColorFilter => ColorFilterIndex > 0;

    public int ColorFilterStrength
    {
        get => _settings.ColorFilterStrength;
        set => UpdateImageSetting(_settings.ColorFilterStrength, Math.Clamp(value, 0, 100), v => _settings.ColorFilterStrength = v);
    }

    [RelayCommand]
    private void ResetLook()
    {
        _settings.SkinSmoothing = 0;
        _settings.LowLight = false;
        _settings.ColorFilter = 0;
        _settings.ColorFilterStrength = 100;
        _settings.Save();
        ApplyImageSettings();
        OnLookChanged();
    }

    private void ApplyLookSettings()
    {
        _pipeline.Enhancer.SkinSmoothing = _settings.SkinSmoothing;
        _pipeline.Enhancer.LowLight = _settings.LowLight;
        _pipeline.Filter.Kind = (ColorFilterKind)Math.Clamp(_settings.ColorFilter, 0, ColorFilter.All.Length - 1);
        _pipeline.Filter.Strength = _settings.ColorFilterStrength;
        ApplyWatermarkSettings();
    }

    private void OnLookChanged()
    {
        OnPropertyChanged(nameof(SkinSmoothing));
        OnPropertyChanged(nameof(LowLight));
        OnPropertyChanged(nameof(ColorFilterIndex));
        OnPropertyChanged(nameof(HasColorFilter));
        OnPropertyChanged(nameof(ColorFilterStrength));
        OnWatermarkChanged();
    }
}
