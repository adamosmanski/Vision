using OpenCvSharp;

namespace Vision.Desktop.Core.Video;

public enum PrivacyMode
{
    Blur = 0,
    Freeze = 1,
    Card = 2,
}

public sealed class PrivacyCurtain : IDisposable
{
    private const int Shrink = 24;
    private const double Darken = 0.65;
    private const double CardDarken = 0.4;

    private readonly byte[] _output = new byte[OutputFormat.BufferSize];
    private readonly Mat _small = new();
    private readonly Lock _gate = new();
    private readonly Mat _cardColor = new();
    private readonly Mat _cardInverse = new();
    private readonly Mat _cardBlend = new();
    private bool _frozen;
    private bool _hasCard;

    public PrivacyMode Mode { get; set; }

    public void Reset()
    {
        lock (_gate)
            _frozen = false;
    }

    public void SetCard(byte[]? premultipliedBgra)
    {
        lock (_gate)
        {
            _hasCard = false;
            if (premultipliedBgra is null || premultipliedBgra.Length != OutputFormat.Width * OutputFormat.Height * 4) return;

            using var card = Mat.FromPixelData(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC4, premultipliedBgra);
            using var alpha = new Mat();
            Cv2.CvtColor(card, _cardColor, ColorConversionCodes.BGRA2BGR);
            Cv2.ExtractChannel(card, alpha, 3);
            Cv2.BitwiseNot(alpha, alpha);
            Cv2.CvtColor(alpha, _cardInverse, ColorConversionCodes.GRAY2BGR);
            _hasCard = true;
        }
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
            target.ConvertTo(target, MatType.CV_8UC3, Mode == PrivacyMode.Card ? CardDarken : Darken);

            if (Mode == PrivacyMode.Card && _hasCard)
            {
                Cv2.Multiply(target, _cardInverse, _cardBlend, 1 / 255.0);
                Cv2.Add(_cardBlend, _cardColor, target);
            }
            return _output;
        }
    }

    public void Dispose()
    {
        _small.Dispose();
        _cardColor.Dispose();
        _cardInverse.Dispose();
        _cardBlend.Dispose();
    }
}
