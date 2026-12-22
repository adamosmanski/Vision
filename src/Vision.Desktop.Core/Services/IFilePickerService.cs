namespace Vision.Desktop.Core.Services;

public interface IFilePickerService
{
    Task<string?> PickFileAsync(string title, string filter);

    Task<string?> PickSettingsFileAsync(string title, string typeName);

    Task<string?> SaveSettingsFileAsync(string title, string typeName, string suggestedName);
}