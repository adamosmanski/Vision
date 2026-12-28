using System.Runtime.InteropServices;

using OpenCvSharp;

namespace Vision.Desktop.Core.Video;

public sealed class ImageEnhancer : IDisposable
{
    private const int MeasureInterval = 10;
    private const double TargetLevel = 118;
    private const double DarkLevel = 105;
    private const double Smoothing = 0.12;
    private const int MotionThreshold = 18;

    private readonly Lock _gate = new();
    private readonly Mat _lut = new(1, 256, MatType.CV_8UC3);
    private readonly byte[] _table = new byte[256 * 3];
    private readonly Mat _measure = new();
    private readonly Mat _previous = new();
    private readonly Mat _difference = new();
    private readonly Mat _differenceGray = new();
    private readonly Mat _motion = new();
    private readonly Mat _small = new();
    private readonly Mat _smoothSmall = new();
    private readonly Mat _smooth = new();
    private readonly Mat _ycrcb = new();
    private readonly Mat _skinSmall = new();
    private readonly Mat _skin = new();
    private readonly Mat _mask = new();
    private readonly Mat _inverse = new();
    private readonly Mat _first = new();
    private readonly Mat _second = new();
    private volatile int _smoothingStrength;
    private volatile bool _lowLight;
    private bool _hasPrevious;
    private int _frame;
    private double _gamma = 1;
    private int _builtGamma = -1;

    public int SkinSmoothing
    {
        get => _smoothingStrength;
        set => _smoothingStrength = Math.Clamp(value, 0, 100);
    }

    public bool LowLight
    {
        get => _lowLight;
        set
        {
            _lowLight = value;
            if (value) return;
            lock (_gate)
            {
                _gamma = 1;
                _hasPrevious = false;
            }
        }
    }

    public void Apply(Mat frame)
    {
        bool lowLight = _lowLight;
        int smoothing = _smoothingStrength;
        if (!lowLight && smoothing == 0) return;

        lock (_gate)
        {
            if (lowLight)
                Brighten(frame);
            if (smoothing > 0)
                Smooth(frame, smoothing);
        }
    }

    private void Brighten(Mat frame)
    {
        if (_frame++ % MeasureInterval == 0)
        {
            Cv2.Resize(frame, _measure, new Size(160, 90), 0, 0, InterpolationFlags.Area);
            var mean = Cv2.Mean(_measure);
            double level = Math.Max(mean.Val0 * 0.114 + mean.Val1 * 0.587 + mean.Val2 * 0.299, 1);
            double target = level < TargetLevel
                ? Math.Clamp(Math.Log(TargetLevel / 255) / Math.Log(level / 255), 0.45, 1)
                : 1;
            _gamma += (target - _gamma) * Smoothing * MeasureInterval / 4;
            _gamma = Math.Clamp(_gamma, 0.45, 1);
        }

        int key = (int)Math.Round(_gamma * 100);
        if (key < 99)
        {
            if (key != _builtGamma)
            {
                for (int v = 0; v < 256; v++)
                {
                    byte mapped = (byte)Math.Clamp(Math.Round(255 * Math.Pow(v / 255.0, _gamma)), 0, 255);
                    _table[v * 3] = _table[v * 3 + 1] = _table[v * 3 + 2] = mapped;
                }
                Marshal.Copy(_table, 0, _lut.Data, _table.Length);
                _builtGamma = key;
            }
            Cv2.LUT(frame, _lut, frame);
        }

        if (_gamma > DarkLevel / TargetLevel)
        {
            _hasPrevious = false;
            return;
        }

        if (!_hasPrevious || _previous.Size() != frame.Size())
        {
            frame.CopyTo(_previous);
            _hasPrevious = true;
            return;
        }

        Cv2.Absdiff(frame, _previous, _difference);
        Cv2.CvtColor(_difference, _differenceGray, ColorConversionCodes.BGR2GRAY);
        Cv2.Threshold(_differenceGray, _motion, MotionThreshold, 255, ThresholdTypes.Binary);
        Cv2.AddWeighted(_previous, 0.55, frame, 0.45, 0, _previous);
        frame.CopyTo(_previous, _motion);
        _previous.CopyTo(frame);
    }

    private void Smooth(Mat frame, int strength)
    {
        var full = frame.Size();
        var half = new Size(full.Width / 2, full.Height / 2);

        Cv2.Resize(frame, _small, half, 0, 0, InterpolationFlags.Area);
        Cv2.BilateralFilter(_small, _smoothSmall, 7, 30 + strength * 0.5, 6);
        Cv2.Resize(_smoothSmall, _smooth, full, 0, 0, InterpolationFlags.Linear);

        Cv2.CvtColor(_small, _ycrcb, ColorConversionCodes.BGR2YCrCb);
        Cv2.InRange(_ycrcb, new Scalar(30, 135, 85), new Scalar(255, 178, 135), _skinSmall);
        Cv2.GaussianBlur(_skinSmall, _skinSmall, new Size(0, 0), 4);
        Cv2.Resize(_skinSmall, _skin, full, 0, 0, InterpolationFlags.Linear);
        _skin.ConvertTo(_skin, MatType.CV_8UC1, strength / 100.0 * 0.85);

        Cv2.CvtColor(_skin, _mask, ColorConversionCodes.GRAY2BGR);
        Cv2.BitwiseNot(_mask, _inverse);
        Cv2.Multiply(_smooth, _mask, _first, 1 / 255.0);
        Cv2.Multiply(frame, _inverse, _second, 1 / 255.0);
        Cv2.Add(_first, _second, frame);
    }

    public void Dispose()
    {
        foreach (var mat in new[] { _lut, _measure, _previous, _difference, _differenceGray, _motion, _small, _smoothSmall, _smooth, _ycrcb, _skinSmall, _skin, _mask, _inverse, _first, _second })
            mat.Dispose();
    }
}
