using System.Runtime.InteropServices;

using OpenCvSharp;

namespace Vision.Desktop.Core.Video;

public enum ColorFilterKind
{
    None = 0,
    Warm = 1,
    Cool = 2,
    BlackWhite = 3,
    Sepia = 4,
    Vintage = 5,
    Vivid = 6,
    Cinematic = 7,
}

public sealed class ColorFilter : IDisposable
{
    public static readonly ColorFilterKind[] All = Enum.GetValues<ColorFilterKind>();

    private const double LumaBlue = 0.114, LumaGreen = 0.587, LumaRed = 0.299;

    private readonly Lock _gate = new();
    private readonly Mat _lut = new(1, 256, MatType.CV_8UC3);
    private readonly Mat _matrix = new(3, 3, MatType.CV_32FC1);
    private readonly Mat _original = new();
    private readonly Mat _mixed = new();
    private readonly byte[] _table = new byte[256 * 3];
    private volatile int _kind;
    private volatile int _strength = 100;
    private int _builtKind = -1;
    private bool _hasMatrix;
    private bool _hasLut;

    public ColorFilterKind Kind
    {
        get => (ColorFilterKind)_kind;
        set => _kind = Enum.IsDefined(value) ? (int)value : 0;
    }

    public int Strength
    {
        get => _strength;
        set => _strength = Math.Clamp(value, 0, 100);
    }

    public void Apply(Mat frame)
    {
        int kind = _kind, strength = _strength;
        if (kind == 0 || strength == 0) return;

        lock (_gate)
        {
            if (kind != _builtKind)
                Build((ColorFilterKind)kind);

            if (strength < 100)
                frame.CopyTo(_original);

            if (_hasMatrix)
            {
                Cv2.Transform(frame, _mixed, _matrix);
                _mixed.CopyTo(frame);
            }

            if (_hasLut)
                Cv2.LUT(frame, _lut, frame);

            if (strength < 100)
            {
                double amount = strength / 100.0;
                Cv2.AddWeighted(frame, amount, _original, 1 - amount, 0, frame);
            }
        }
    }

    private void Build(ColorFilterKind kind)
    {
        _builtKind = (int)kind;
        _hasMatrix = false;
        _hasLut = false;

        switch (kind)
        {
            case ColorFilterKind.Warm:
                SetLut(v => v * 0.9, v => v * 1.01, v => v * 1.07 + 8);
                break;
            case ColorFilterKind.Cool:
                SetLut(v => v * 1.08 + 8, v => v * 1.01, v => v * 0.9);
                break;
            case ColorFilterKind.BlackWhite:
                SetMatrix(
                    LumaBlue, LumaGreen, LumaRed,
                    LumaBlue, LumaGreen, LumaRed,
                    LumaBlue, LumaGreen, LumaRed);
                SetLut(Contrast(1.12), Contrast(1.12), Contrast(1.12));
                break;
            case ColorFilterKind.Sepia:
                SetMatrix(
                    0.131, 0.534, 0.272,
                    0.168, 0.686, 0.349,
                    0.189, 0.769, 0.393);
                break;
            case ColorFilterKind.Vintage:
                Saturation(0.7);
                SetLut(v => 26 + v * 0.74, v => 18 + v * 0.8, v => 22 + v * 0.84);
                break;
            case ColorFilterKind.Vivid:
                Saturation(1.4);
                SetLut(Contrast(1.08), Contrast(1.08), Contrast(1.08));
                break;
            case ColorFilterKind.Cinematic:
                Saturation(0.9);
                SetLut(
                    v => v + 22 * Shadows(v) - 10 * Highlights(v),
                    v => v + 6 * Shadows(v),
                    v => v - 8 * Shadows(v) + 18 * Highlights(v));
                break;
        }
    }

    private static Func<double, double> Contrast(double factor) => v => (v - 128) * factor + 128;

    private static double Shadows(double v) => Math.Clamp(1 - v / 128, 0, 1);

    private static double Highlights(double v) => Math.Clamp((v - 128) / 127, 0, 1);

    private void Saturation(double s)
    {
        double k = 1 - s;
        SetMatrix(
            k * LumaBlue + s, k * LumaGreen, k * LumaRed,
            k * LumaBlue, k * LumaGreen + s, k * LumaRed,
            k * LumaBlue, k * LumaGreen, k * LumaRed + s);
    }

    private void SetMatrix(params double[] values)
    {
        var data = new float[9];
        for (int i = 0; i < 9; i++)
            data[i] = (float)values[i];
        Marshal.Copy(data, 0, _matrix.Data, 9);
        _hasMatrix = true;
    }

    private void SetLut(Func<double, double> blue, Func<double, double> green, Func<double, double> red)
    {
        for (int v = 0; v < 256; v++)
        {
            _table[v * 3] = Clamp(blue(v));
            _table[v * 3 + 1] = Clamp(green(v));
            _table[v * 3 + 2] = Clamp(red(v));
        }
        Marshal.Copy(_table, 0, _lut.Data, _table.Length);
        _hasLut = true;
    }

    private static byte Clamp(double value) => (byte)Math.Clamp(Math.Round(value), 0, 255);

    public void Dispose()
    {
        _lut.Dispose();
        _matrix.Dispose();
        _original.Dispose();
        _mixed.Dispose();
    }
}
