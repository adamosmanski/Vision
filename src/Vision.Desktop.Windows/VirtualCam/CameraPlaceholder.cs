using System.IO;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Windows.Platform;
using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Windows.VirtualCam;

internal static class CameraPlaceholder
{
    private const int Width = 1280;
    private const int Height = 720;
    private const uint Magic = 0x48504356;
    private const byte Red = 0x16, Green = 0x18, Blue = 0x1D;

    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Vision", "VisionCamera", "placeholder.bgr");

    public static void Update()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(new Action(Update));
            return;
        }

        byte[] card;
        try
        {
            card = CardRenderer.Render(Loc.T("Camera.PlaceholderTitle"), Loc.T("Camera.PlaceholderHint"), Width, Height);
        }
        catch (Exception ex) when (ex is InvalidOperationException or OutOfMemoryException)
        {
            AppLog.Warn("Could not draw the camera placeholder", ex);
            return;
        }

        _ = Task.Run(() => Save(card));
    }

    private static void Save(byte[] card)
    {
        var data = new byte[16 + Width * Height * 3];
        BitConverter.TryWriteBytes(data.AsSpan(0, 4), Magic);
        BitConverter.TryWriteBytes(data.AsSpan(4, 4), (uint)Width);
        BitConverter.TryWriteBytes(data.AsSpan(8, 4), (uint)Height);

        for (int i = 0, o = 16; i < card.Length; i += 4, o += 3)
        {
            int inverse = 255 - card[i + 3];
            data[o] = (byte)(card[i] + Blue * inverse / 255);
            data[o + 1] = (byte)(card[i + 1] + Green * inverse / 255);
            data[o + 2] = (byte)(card[i + 2] + Red * inverse / 255);
        }

        try
        {
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length == data.Length
                && File.ReadAllBytes(FilePath).AsSpan().SequenceEqual(data))
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string temporary = FilePath + ".tmp";
            File.WriteAllBytes(temporary, data);
            File.Move(temporary, FilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("Could not save the camera placeholder", ex);
        }
    }
}
