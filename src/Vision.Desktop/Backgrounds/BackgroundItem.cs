using System.Windows.Media.Imaging;

namespace Vision.Desktop.Backgrounds;

public sealed class BackgroundItem
{
    public static BackgroundItem None { get; } = new() { Name = "Brak tła" };

    public required string Name { get; init; }
    public string? FilePath { get; init; }
    public bool IsVideo { get; init; }
    public bool IsUserAdded { get; init; }
    public BitmapSource? Thumbnail { get; init; }
    public bool IsNone => FilePath is null;
}