using System.Runtime.InteropServices;
using OpenCvSharp;
using Vision.Desktop.Backgrounds;
using Vision.Desktop.Effects;
using Vision.Desktop.Segmentation;


namespace Vision.Desktop.Video;

public sealed class BackgroundCompositor(BackgroundMatter matter) : IDisposable
{
    private readonly Mat _small = new();
    private readonly Mat _weightsSmall = new();
    private readonly Mat _weights = new();
    private readonly Mat _inverse = new();
    private readonly Mat _blended = new();
    private readonly byte[] _smallBytes = new byte[BackgroundMatter.Width * BackgroundMatter.Height * 3];
    private IBackgroundSource? _background;

    public string Provider => matter.Provider;

    public double MattingMs => matter.LastMs;

    public IBackgroundSource? ReplaceBackground(IBackgroundSource? background) =>
        Interlocked.Exchange(ref _background, background);

    public void Apply(byte[] frame, TeleportEffect teleport)
    {
        if (_background?.CurrentFrame is not { } background) return;

        using var person = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, frame);
        using var scene = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, background);

        var effect = teleport.Advance();
        if (effect.IsHidden)
        {
            scene.CopyTo(person);
            return;
        }

        Cv2.Resize(person, _small, new Size(BackgroundMatter.Width, BackgroundMatter.Height), 0, 0, InterpolationFlags.Area);
        Marshal.Copy(_small.Data, _smallBytes, 0, _smallBytes.Length);
        var alpha = matter.Process(_smallBytes);

        using (var alphaSmall = Mat.FromPixelData(BackgroundMatter.Height, BackgroundMatter.Width, MatType.CV_8UC1, alpha))
            alphaSmall.ConvertTo(_weightsSmall, MatType.CV_32F, 1.0 / 255);
        Cv2.Resize(_weightsSmall, _weights, new Size(OutputFormat.Width, OutputFormat.Height), 0, 0, InterpolationFlags.Linear);

        if (effect.IsActive)
            teleport.Transform(person, _weights, effect);

        _weights.ConvertTo(_inverse, MatType.CV_32F, -1.0, 1.0);
        Cv2.BlendLinear(person, scene, _weights, _inverse, _blended);

        if (effect.IsActive)
            teleport.AddGlow(_blended, _weights, effect);

        _blended.CopyTo(person);
    }

    public void Dispose()
    {
        ReplaceBackground(null)?.Dispose();
        matter.Dispose();
        _small.Dispose();
        _weightsSmall.Dispose();
        _weights.Dispose();
        _inverse.Dispose();
        _blended.Dispose();
    }
}