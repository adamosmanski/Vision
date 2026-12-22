namespace Vision.Mobile.Camera;

public static class VideoEncoding
{
    private static volatile bool _useH264;
    private static int _keyframeRequested;

    public static bool IsSupported { get; set; }

    public static bool UseH264
    {
        get => _useH264;
        set
        {
            _useH264 = value && IsSupported;
            if (_useH264) RequestKeyframe();
        }
    }

    public static event Action? EncoderFailed;

    public static void RequestKeyframe() => Interlocked.Exchange(ref _keyframeRequested, 1);

    public static bool TakeKeyframeRequest() => Interlocked.Exchange(ref _keyframeRequested, 0) == 1;

    public static void ReportFailure()
    {
        IsSupported = false;
        _useH264 = false;
        EncoderFailed?.Invoke();
    }
}
