using System.Diagnostics;

using OpenCvSharp;

using Vision.Desktop.Video;

namespace Vision.Desktop.Effects;

public sealed class TeleportEffect : IDisposable
{
    public enum State { Visible, Vanishing, Gone, Appearing }

    private const double DurationSeconds = 0.9;
    private static readonly Scalar TintColor = new(255, 245, 225);
    private static readonly Scalar GlowColor = new(255, 235, 170);

    private readonly Lock _lock = new();
    private readonly Mat _tint = new(OutputFormat.Height, OutputFormat.Width, MatType.CV_8UC3, TintColor);
    private readonly Mat _warped = new();
    private readonly Mat _warpedWeights = new();
    private readonly Mat _glow = new();
    private readonly Mat _glow3 = new();
    private readonly Mat _glow8 = new();

    private State _state = State.Visible;
    private double _progress;
    private long _lastTick = Stopwatch.GetTimestamp();

    public State Current
    {
        get { lock (_lock) return _state; }
    }

    public void Toggle()
    {
        lock (_lock)
        {
            (_state, _progress) = _state switch
            {
                State.Visible => (State.Vanishing, 0.0),
                State.Gone => (State.Appearing, 0.0),
                _ => (_state, _progress),
            };
        }
    }

    public void Reset()
    {
        lock (_lock) (_state, _progress) = (State.Visible, 0.0);
    }

    public TeleportFrame Advance()
    {
        lock (_lock)
        {
            var now = Stopwatch.GetTimestamp();
            var elapsed = Math.Min(Stopwatch.GetElapsedTime(_lastTick, now).TotalSeconds, 0.2);
            _lastTick = now;

            if (_state is State.Vanishing or State.Appearing)
            {
                _progress += elapsed / DurationSeconds;
                if (_progress >= 1)
                {
                    _progress = 1;
                    _state = _state == State.Vanishing ? State.Gone : State.Visible;
                }
            }

            return _state switch
            {
                State.Visible => TeleportFrame.None,
                State.Gone => TeleportFrame.Hidden,
                State.Vanishing => TeleportFrame.At((float)_progress),
                _ => TeleportFrame.At(1f - (float)_progress),
            };
        }
    }

    public void Transform(Mat person, Mat weights, in TeleportFrame frame)
    {
        if (frame.Tint > 0)
            Cv2.AddWeighted(person, 1 - frame.Tint, _tint, frame.Tint, 0, person);

        if (frame.Squeeze < 1)
        {
            var moments = Cv2.Moments(weights);
            double cx = moments.M00 > 1 ? moments.M10 / moments.M00 : OutputFormat.Width / 2.0;
            double s = frame.Squeeze;

            using var matrix = new Mat(2, 3, MatType.CV_64FC1);
            matrix.Set(0, 0, s); matrix.Set(0, 1, 0.0); matrix.Set(0, 2, cx * (1 - s));
            matrix.Set(1, 0, 0.0); matrix.Set(1, 1, 1.0); matrix.Set(1, 2, 0.0);

            Cv2.WarpAffine(person, _warped, matrix, person.Size());
            Cv2.WarpAffine(weights, _warpedWeights, matrix, weights.Size());
            _warped.CopyTo(person);
            _warpedWeights.CopyTo(weights);
        }

        if (frame.Opacity < 1)
            Cv2.Multiply(weights, Scalar.All(frame.Opacity), weights);
    }

    public void AddGlow(Mat output, Mat weights, in TeleportFrame frame)
    {
        if (frame.Glow <= 0) return;

        Cv2.GaussianBlur(weights, _glow, new Size(0, 0), sigmaX: 28, sigmaY: 6);
        Cv2.Merge([_glow, _glow, _glow], _glow3); 
        var color = new Scalar(GlowColor.Val0 * frame.Glow, GlowColor.Val1 * frame.Glow, GlowColor.Val2 * frame.Glow);
        Cv2.Multiply(_glow3, color, _glow3);
        _glow3.ConvertTo(_glow8, MatType.CV_8UC3);
        Cv2.Add(output, _glow8, output);
    }

    public void Dispose()
    {
        _tint.Dispose();
        _warped.Dispose();
        _warpedWeights.Dispose();
        _glow.Dispose();
        _glow3.Dispose();
        _glow8.Dispose();
    }
}