using System.Runtime.InteropServices;

using Microsoft.ML.OnnxRuntime;

using OpenCvSharp;

using Vision.Desktop.Core.Segmentation;

namespace Vision.Desktop.Core.Video;

public sealed class PersonTracker : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(150);

    private readonly Lock _lock = new();
    private readonly Mat _small = new();
    private readonly byte[] _smallBytes = new byte[BackgroundMatter.Width * BackgroundMatter.Height * 3];
    private BackgroundMatter? _matter;
    private Task? _loading;
    private long _lastSample;
    private int _busy;
    private Rect2f? _person;
    private bool _measured;
    private bool _visible;
    private const double VisibleCoverage = 0.02;
    private bool _disposed;

    public bool UseGpu { get; set; } = true;

    public event Action<string>? LoadFailed;

    public Rect2f? Person
    {
        get { lock (_lock) return _person; }
    }

    public bool HasMeasurement
    {
        get { lock (_lock) return _measured; }
    }

    public bool IsPersonVisible
    {
        get { lock (_lock) return _visible; }
    }

    public void Submit(Mat frame)
    {
        if (_disposed) return;

        if (_matter is null)
        {
            _loading ??= Task.Run(Load);
            return;
        }

        long now = Environment.TickCount64;
        if (now - Interlocked.Read(ref _lastSample) < Interval.TotalMilliseconds) return;
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        Interlocked.Exchange(ref _lastSample, now);

        Cv2.Resize(frame, _small, new Size(BackgroundMatter.Width, BackgroundMatter.Height), 0, 0, InterpolationFlags.Area);
        Marshal.Copy(_small.Data, _smallBytes, 0, _smallBytes.Length);

        _ = Task.Run(() =>
        {
            try
            {
                Measure();
            }
            catch (Exception ex) when (ex is OnnxRuntimeException or OpenCVException)
            {
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }

    public void Reload()
    {
        lock (_lock)
        {
            _matter?.Dispose();
            _matter = null;
            _loading = null;
            _person = null;
            _visible = false;
            _measured = false;
        }
    }

    private void Load()
    {
        try
        {
            var matter = new BackgroundMatter(AppPaths.MattingModel, UseGpu);
            lock (_lock)
            {
                if (_disposed)
                    matter.Dispose();
                else
                    _matter = matter;
            }
        }
        catch (Exception ex) when (ex is OnnxRuntimeException or IOException or DllNotFoundException or EntryPointNotFoundException or TypeInitializationException)
        {
            LoadFailed?.Invoke(ex.Message);
        }
    }

    private void Measure()
    {
        byte[] alpha;
        lock (_lock)
        {
            if (_matter is null || _disposed) return;
            alpha = _matter.Process(_smallBytes);
        }

        using var mask = Mat.FromPixelData(BackgroundMatter.Height, BackgroundMatter.Width, MatType.CV_8UC1, alpha);
        using var inside = new Mat();
        Cv2.Threshold(mask, inside, 128, 255, ThresholdTypes.Binary);
        var box = Cv2.BoundingRect(inside);

        Rect2f? person = box.Width < 8 || box.Height < 8
            ? null
            : new Rect2f(
                (float)box.X / BackgroundMatter.Width,
                (float)box.Y / BackgroundMatter.Height,
                (float)box.Width / BackgroundMatter.Width,
                (float)box.Height / BackgroundMatter.Height);

        bool visible = Cv2.CountNonZero(inside) > inside.Rows * inside.Cols * VisibleCoverage;

        lock (_lock)
        {
            _person = person;
            _visible = visible;
            _measured = true;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _matter?.Dispose();
            _matter = null;
        }
        _small.Dispose();
    }
}
