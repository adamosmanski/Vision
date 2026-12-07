namespace Vision.Desktop.Services;

public interface IFilePickerService
{
    string? PickFile(string title, string filter);
}