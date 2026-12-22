using OpenCvSharp;

namespace Vision.Desktop.Core.Video;

public enum PrivacyMode
{
    Blur = 0,
    Freeze = 1,
}

public sealed class PrivacyCurtain : IDisposable
{
    private const int Shrink = 24;
    private const double Darken = 0.65;

    private readonly byte[] _output = new byte[OutputFormat.BufferSize];
    private readonly Mat _small = new();
    private readonly Lock _gate = new();
    private bool _frozen;

    public PrivacyMode Mode { get; set; }

    public void Reset()
    {
        lock (_gate)
            _frozen = false;
    }

    public byte[] Apply(byte[] frame)
    {
        lock (_gate)
        {
            if (Mode == PrivacyMode.Freeze)
            {
                if (!_frozen)
                {
                    Buffer.BlockCopy(frame, 0, _output, 0, OutputFormat.BufferSize);
                    _frozen = true;
                }
                return _output;
            }

            using var source = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, frame);
            using var target = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, _output);
            Cv2.Resize(source, _small, new Size(OutputFormat.Width / Shrink, OutputFormat.Height / Shrink), 0, 0, InterpolationFlags.Area);
            Cv2.GaussianBlur(_small, _small, new Size(0, 0), 1.5);
            Cv2.Resize(_small, target, new Size(OutputFormat.Width, OutputFormat.Height), 0, 0, InterpolationFlags.Linear);
            target.ConvertTo(target, MatType.CV_8UC3, Darken);
            return _output;
        }
    }

    public void Dispose() => _small.Dispose();
}
