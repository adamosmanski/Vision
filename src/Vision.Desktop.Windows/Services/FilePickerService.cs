using Microsoft.Win32;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Settings;

namespace Vision.Desktop.Windows.Services;

public sealed class FilePickerService : IFilePickerService
{
    public Task<string?> PickFileAsync(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter };
        return Task.FromResult(dialog.ShowDialog() == true ? dialog.FileName : null);
    }

    public Task<string?> PickSettingsFileAsync(string title, string typeName)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = SettingsFilter(typeName) };
        return Task.FromResult(dialog.ShowDialog() == true ? dialog.FileName : null);
    }

    public Task<string?> SaveSettingsFileAsync(string title, string typeName, string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Title = title,
            Filter = SettingsFilter(typeName),
            FileName = suggestedName,
            DefaultExt = SettingsTransfer.Extension,
            AddExtension = true,
            OverwritePrompt = true,
        };
        return Task.FromResult(dialog.ShowDialog() == true ? dialog.FileName : null);
    }

    private static string SettingsFilter(string typeName) => $"{typeName} (*{SettingsTransfer.Extension})|*{SettingsTransfer.Extension}";
}
