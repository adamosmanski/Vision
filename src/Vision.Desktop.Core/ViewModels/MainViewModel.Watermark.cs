using System.Reflection;

using CommunityToolkit.Mvvm.Input;
using OpenCvSharp;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Video;
using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    private const string WatermarkFilter = "*.png;*.jpg;*.jpeg;*.bmp";

    private Mat? _watermarkSource;
    private string? _watermarkSourcePath = "\0";

    public bool WatermarkEnabled
    {
        get => _settings.WatermarkEnabled;
        set => UpdateImageSetting(_settings.WatermarkEnabled, value, v => _settings.WatermarkEnabled = v);
    }

    public IReadOnlyList<string> WatermarkCorners =>
    [
        Loc.T("Watermark.TopLeft"),
        Loc.T("Watermark.TopRight"),
        Loc.T("Watermark.BottomLeft"),
        Loc.T("Watermark.BottomRight"),
    ];

    public int WatermarkCornerIndex
    {
        get => Math.Clamp(_settings.WatermarkCorner, 0, 3);
        set => UpdateImageSetting(_settings.WatermarkCorner, Math.Clamp(value, 0, 3), v => _settings.WatermarkCorner = v);
    }

    public int WatermarkSize
    {
        get => _settings.WatermarkSize;
        set => UpdateImageSetting(_settings.WatermarkSize, Math.Clamp(value, 5, 40), v => _settings.WatermarkSize = v);
    }

    public int WatermarkOpacity
    {
        get => _settings.WatermarkOpacity;
        set => UpdateImageSetting(_settings.WatermarkOpacity, Math.Clamp(value, 10, 100), v => _settings.WatermarkOpacity = v);
    }

    public bool HasCustomWatermark => !string.IsNullOrEmpty(_settings.WatermarkImage);

    public string WatermarkImageText => Loc.T("Watermark.Image",
        HasCustomWatermark ? Path.GetFileName(_settings.WatermarkImage!) : Loc.T("Watermark.VisionLogo"));

    [RelayCommand]
    private async Task ChooseWatermarkAsync()
    {
        string? path = await _platform.FilePicker.PickFileAsync(Loc.T("Watermark.PickTitle"),
            Loc.T("Backgrounds.Filter") + "|" + WatermarkFilter);
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            using var probe = Cv2.ImRead(path, ImreadModes.Unchanged);
            if (probe.Empty()) throw new InvalidDataException(Path.GetFileName(path));

            string folder = Path.Combine(AppPaths.UserData, "Watermark");
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder))
                File.Delete(old);
            string target = Path.Combine(folder, "watermark" + Path.GetExtension(path).ToLowerInvariant());
            File.Copy(path, target, overwrite: true);

            _settings.WatermarkImage = target;
            _settings.WatermarkEnabled = true;
            _settings.SaveSoon();
            ApplyImageSettings();
            OnWatermarkChanged();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or OpenCVException)
        {
            Status = Loc.T("Watermark.LoadFailed", ex.Message);
        }
    }

    [RelayCommand]
    private void UseVisionWatermark()
    {
        if (!HasCustomWatermark) return;
        _settings.WatermarkImage = null;
        _settings.SaveSoon();
        ApplyImageSettings();
        OnWatermarkChanged();
    }

    private void ApplyWatermarkSettings()
    {
        if (!_settings.WatermarkEnabled)
        {
            _pipeline.Watermark.Configure(null, WatermarkCorner.BottomRight, 0, 0, 0, 0);
            return;
        }

        var source = WatermarkSource();
        _pipeline.Watermark.Configure(source, (WatermarkCorner)Math.Clamp(_settings.WatermarkCorner, 0, 3),
            _settings.WatermarkSize, _settings.WatermarkOpacity, OutputFormat.Width, OutputFormat.Height);
    }

    private Mat? WatermarkSource()
    {
        string? path = _settings.WatermarkImage;
        if (_watermarkSource is not null && _watermarkSourcePath == path) return _watermarkSource;

        _watermarkSource?.Dispose();
        _watermarkSource = null;
        _watermarkSourcePath = path;

        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                var custom = Cv2.ImRead(path, ImreadModes.Unchanged);
                if (!custom.Empty()) return _watermarkSource = custom;
                custom.Dispose();
                AppLog.Info("Watermark image could not be read: " + path);
            }

            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Vision.Watermark.png");
            if (stream is null) return null;
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var logo = Cv2.ImDecode(buffer.ToArray(), ImreadModes.Unchanged);
            if (logo.Empty())
            {
                logo.Dispose();
                return null;
            }
            return _watermarkSource = logo;
        }
        catch (OpenCVException ex)
        {
            AppLog.Info("Watermark image failed: " + ex.Message);
            return null;
        }
    }

    private void OnWatermarkChanged()
    {
        OnPropertyChanged(nameof(WatermarkEnabled));
        OnPropertyChanged(nameof(WatermarkCorners));
        OnPropertyChanged(nameof(WatermarkCornerIndex));
        OnPropertyChanged(nameof(WatermarkSize));
        OnPropertyChanged(nameof(WatermarkOpacity));
        OnPropertyChanged(nameof(HasCustomWatermark));
        OnPropertyChanged(nameof(WatermarkImageText));
    }

    private void DisposeWatermark()
    {
        _watermarkSource?.Dispose();
        _watermarkSource = null;
    }
}
