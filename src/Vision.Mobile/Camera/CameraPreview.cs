namespace Vision.Mobile.Camera;

public sealed class CameraPreview : View
{
    public event Action<byte[], int>? FrameReady;

    public event Action<byte[], int, bool>? VideoReady;

    public event Action<string>? CodeDetected;

    public event Action<double, double>? FocusTapped;

    public event Action<double>? ZoomChanged;

    public event Action<CameraFeatures>? FeaturesChanged;

    internal event Action? ZoomRequested;

    internal event Action? TorchRequested;

    internal event Action? ExposureRequested;

    internal event Action? RotationRequested;

    internal event Action? RebindRequested;

    public CameraPreview(bool useFrontCamera = false, bool scanMode = false)
    {
        UseFrontCamera = useFrontCamera;
        ScanMode = scanMode;
    }

    public bool UseFrontCamera { get; private set; }

    public bool ScanMode { get; }

    public double Zoom { get; private set; }

    public bool Torch { get; private set; }

    public double Exposure { get; private set; }

    public CameraFeatures Features { get; private set; }

    public void SetTorch(bool on)
    {
        Torch = on;
        TorchRequested?.Invoke();
    }

    public void SetExposure(double exposure)
    {
        Exposure = Math.Clamp(exposure, -1, 1);
        ExposureRequested?.Invoke();
    }

    internal void RaiseFeaturesChanged(CameraFeatures features)
    {
        Features = features;
        FeaturesChanged?.Invoke(features);
    }

    public void SetZoom(double zoom)
    {
        Zoom = Math.Clamp(zoom, 0, 1);
        ZoomRequested?.Invoke();
    }

    internal void RaiseZoomChanged(double zoom)
    {
        Zoom = Math.Clamp(zoom, 0, 1);
        ZoomChanged?.Invoke(Zoom);
    }

    public void SwitchCamera()
    {
        UseFrontCamera = !UseFrontCamera;
        RebindRequested?.Invoke();
    }

    public void ApplySettings() => RebindRequested?.Invoke();

    public void UpdateRotation() => RotationRequested?.Invoke();

    internal void RaiseFrameReady(byte[] jpeg, int rotation) => FrameReady?.Invoke(jpeg, rotation);

    internal void RaiseVideoReady(byte[] data, int rotation, bool keyframe) => VideoReady?.Invoke(data, rotation, keyframe);

    internal void RaiseCodeDetected(string text) => CodeDetected?.Invoke(text);

    internal void RaiseFocusTapped(double x, double y) => FocusTapped?.Invoke(x, y);
}
