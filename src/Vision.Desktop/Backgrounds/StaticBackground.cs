using System.IO;
using System.Runtime.InteropServices;

using OpenCvSharp;

using Vision.Desktop.Video;

namespace Vision.Desktop.Backgrounds;

public sealed class StaticBackground : IBackgroundSource
{
    public StaticBackground(string path)
    {
        using var image = Cv2.ImDecode(File.ReadAllBytes(path), ImreadModes.Color);
        if (image.Empty())
            throw new InvalidDataException("Nie można odczytać obrazu: " + Path.GetFileName(path));

        using var fitted = new Mat();
        ImageFit.Cover(image, fitted, OutputFormat.Width, OutputFormat.Height);

        var frame = new byte[OutputFormat.BufferSize];
        Marshal.Copy(fitted.Data, frame, 0, frame.Length);
        CurrentFrame = frame;
    }

    public byte[]? CurrentFrame { get; }

    public void Dispose() { }
}