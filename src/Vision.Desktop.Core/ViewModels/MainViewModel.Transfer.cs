using System.Text.Json;

using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Settings;
using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    [RelayCommand]
    private async Task ExportSettingsAsync()
    {
        string? path = await _platform.FilePicker.SaveSettingsFileAsync(
            Loc.T("Transfer.ExportTitle"), Loc.T("Transfer.FileType"), $"Vision-{DateTime.Now:yyyy-MM-dd}{SettingsTransfer.Extension}");
        if (path is null) return;

        try
        {
            _settings.Save();
            await Task.Run(() => SettingsTransfer.Export(_settings, path, VersionNumber));
            AppLog.Info("Settings exported to " + path);
            Status = Loc.T("Transfer.Exported", Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("Settings export failed", ex);
            Status = Loc.T("Transfer.Failed", ex.Message);
        }
    }

    [RelayCommand]
    private async Task ImportSettingsAsync()
    {
        string? path = await _platform.FilePicker.PickSettingsFileAsync(Loc.T("Transfer.ImportTitle"), Loc.T("Transfer.FileType"));
        if (path is null) return;

        try
        {
            var result = SettingsTransfer.Import(_settings, path);
            AppLog.Info($"Settings imported from {path} ({result.Backgrounds} backgrounds)");
            Status = Loc.T("Transfer.Imported", result.Backgrounds);
            IsImportRestartNeeded = true;
            OnPropertyChanged(nameof(IsImportRestartNeeded));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                                       or JsonException or SettingsTransferException)
        {
            AppLog.Warn("Settings import failed", ex);
            Status = Loc.T("Transfer.InvalidFile");
        }
    }

    public bool IsImportRestartNeeded { get; private set; }

    public event Action? CloseRequested;

    [RelayCommand]
    private void RestartApp()
    {
        _settings.Save();
        if (!Services.AppRestart.TryStart())
        {
            Status = Loc.T("Restart.Failed");
            return;
        }
        CloseRequested?.Invoke();
    }
}
