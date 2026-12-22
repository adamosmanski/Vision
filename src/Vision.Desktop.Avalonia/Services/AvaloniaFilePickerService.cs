using Avalonia.Controls;
using Avalonia.Platform.Storage;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Settings;

namespace Vision.Desktop.Avalonia.Services;

public sealed class AvaloniaFilePickerService(Window owner) : IFilePickerService
{
    public async Task<string?> PickFileAsync(string title, string filter)
    {
        var patterns = BackgroundLibrary.FilePatterns;
        var fileType = new FilePickerFileType(title) { Patterns = patterns };
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [fileType],
        });

        if (files.Count == 0) return null;
        return files[0].TryGetLocalPath() ?? files[0].Path.LocalPath;
    }

    public async Task<string?> PickSettingsFileAsync(string title, string typeName)
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [SettingsType(typeName)],
        });

        if (files.Count == 0) return null;
        return files[0].TryGetLocalPath() ?? files[0].Path.LocalPath;
    }

    public async Task<string?> SaveSettingsFileAsync(string title, string typeName, string suggestedName)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = SettingsTransfer.Extension.TrimStart('.'),
            ShowOverwritePrompt = true,
            FileTypeChoices = [SettingsType(typeName)],
        });

        if (file is null) return null;
        string path = file.TryGetLocalPath() ?? file.Path.LocalPath;
        return path.EndsWith(SettingsTransfer.Extension, StringComparison.OrdinalIgnoreCase) ? path : path + SettingsTransfer.Extension;
    }

    private static FilePickerFileType SettingsType(string typeName) =>
        new(typeName) { Patterns = ["*" + SettingsTransfer.Extension] };
}
