using System;
using System.Collections.Generic;
using System.Text;

namespace Vision.Mobile.Camera;

public sealed class CameraPreview : View
{
    public event Action<byte[], int>? FrameReady;

    internal event Action? RebindRequested;

    public CameraPreview(bool useFrontCamera = false) => UseFrontCamera = useFrontCamera;

    public bool UseFrontCamera { get; private set; }

    public void SwitchCamera()
    {
        UseFrontCamera = !UseFrontCamera;
        RebindRequested?.Invoke();
    }

    public void ApplySettings() => RebindRequested?.Invoke();

    internal void RaiseFrameReady(byte[] jpeg, int rotation) => FrameReady?.Invoke(jpeg, rotation);
}