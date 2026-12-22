using Android.Hardware.Camera2;
using Android.Runtime;
using AndroidX.Camera.Camera2.InterOp;
using AndroidX.Camera.Core;
using AndroidX.Camera.Core.ResolutionSelector;
using AndroidX.Camera.Lifecycle;
using AndroidX.Camera.View;
using AndroidX.Core.Content;
using AndroidX.Lifecycle;

using Java.Util.Concurrent;

using Microsoft.Maui.Handlers;

using Vision.Mobile.Camera;

using Range = Android.Util.Range;

namespace Vision.Mobile.Platforms.Camera;

public class CameraPreviewHandler : ViewHandler<CameraPreview, PreviewView>
{
    private ProcessCameraProvider? _provider;
    private Preview? _preview;
    private ImageAnalysis? _analysis;
    private ICamera? _camera;
    private Range? _frameRate;
    private bool _frameRateChecked;
    private Stabilization _stabilization;
    private bool _stabilizationChecked;
    private readonly IExecutorService _analysisExecutor = Executors.NewSingleThreadExecutor()!;
    private bool _disconnected;

    public CameraPreviewHandler() : base(ViewHandler.ViewMapper) { }

    protected override PreviewView CreatePlatformView()
        => new PreviewView(MauiContext!.Context!);

    protected override void ConnectHandler(PreviewView platformView)
    {
        base.ConnectHandler(platformView);
        VirtualView.RebindRequested += Rebind;
        VirtualView.ZoomRequested += ApplyZoom;
        VirtualView.TorchRequested += ApplyTorch;
        VirtualView.ExposureRequested += ApplyExposure;
        VirtualView.RotationRequested += ApplyRotation;
        platformView.SetOnTouchListener(new FocusListener(this, new Android.Views.ScaleGestureDetector(MauiContext!.Context!, new PinchListener(this))));

        var context = MauiContext!.Context!;
        var executor = ContextCompat.GetMainExecutor(context);
        var future = ProcessCameraProvider.GetInstance(context);

        future.AddListener(new Java.Lang.Runnable(() =>
        {
            if (_disconnected) return;

            _provider = future.Get()!.JavaCast<ProcessCameraProvider>()!;
            Bind();
        }), executor);
    }

    private Preview CreatePreview()
    {
        var builder = new Preview.Builder();
        if (_frameRate is not null)
            builder.SetTargetFrameRate(_frameRate);
        ApplyStabilization(new Camera2Interop.Extender(builder));
        var preview = builder.Build()!.JavaCast<Preview>()!;
        preview.SetSurfaceProvider(ContextCompat.GetMainExecutor(MauiContext!.Context!), PlatformView.SurfaceProvider);
        return preview;
    }

    private ImageAnalysis CreateAnalysis()
    {
        var (w, h) = VirtualView.ScanMode ? (1280, 720) : (CameraSettings.Resolution.Width, CameraSettings.Resolution.Height);

        var resolution = new ResolutionSelector.Builder()
            .SetResolutionStrategy(new ResolutionStrategy(
                new Android.Util.Size(w, h),
                ResolutionStrategy.FallbackRuleClosestHigherThenLower))!
            .Build()!;

        var builder = new ImageAnalysis.Builder()
            .SetResolutionSelector(resolution)!
            .SetBackpressureStrategy(ImageAnalysis.StrategyKeepOnlyLatest)!;
        ApplyStabilization(new Camera2Interop.Extender(builder));
        var analysis = builder.Build()!.JavaCast<ImageAnalysis>()!;

        Action<string>? onCode = VirtualView.ScanMode ? code => VirtualView?.RaiseCodeDetected(code) : null;
        analysis.SetAnalyzer(
            _analysisExecutor,
            new FrameAnalyzer(
                (jpeg, rotation) => VirtualView?.RaiseFrameReady(jpeg, rotation),
                onCode,
                VirtualView.ScanMode ? null : (data, rotation, keyframe) => VirtualView?.RaiseVideoReady(data, rotation, keyframe)));

        return analysis;
    }

    private void Rebind()
    {
        _frameRate = null;
        _frameRateChecked = false;
        _stabilization = default;
        _stabilizationChecked = false;
        Bind();
    }

    private void Bind()
    {
        if (_disconnected || _provider is null || VirtualView is null) return;

        var selector = VirtualView.UseFrontCamera
            ? CameraSelector.DefaultFrontCamera!
            : CameraSelector.DefaultBackCamera!;

        _preview = CreatePreview();
        _analysis = CreateAnalysis();

        _provider.UnbindAll();
        _camera = _provider.BindToLifecycle(
            (ILifecycleOwner)Platform.CurrentActivity!, selector, _preview, _analysis);
        ApplyZoom();
        ApplyExposure();
        ApplyTorch();
        ReportFeatures();

        if (VirtualView.ScanMode) return;

        bool again = false;
        if (!_stabilizationChecked)
        {
            _stabilizationChecked = true;
            _stabilization = CameraSettings.Stabilization ? PickStabilization(_camera) : default;
            again |= _stabilization.Any;
        }

        if (!_frameRateChecked && CameraSettings.FrameRate > 30)
        {
            _frameRateChecked = true;
            _frameRate = PickFrameRate(_camera, CameraSettings.FrameRate);
            again |= _frameRate is not null;
        }

        if (again)
            Bind();
    }

    private void ApplyStabilization(Camera2Interop.Extender extender)
    {
        if (!_stabilization.Any || VirtualView?.ScanMode != false) return;

        try
        {
            if (_stabilization.Optical)
                extender.SetCaptureRequestOption(CaptureRequest.LensOpticalStabilizationMode!, Java.Lang.Integer.ValueOf((int)LensOpticalStabilizationMode.On));
            if (_stabilization.Video)
                extender.SetCaptureRequestOption(CaptureRequest.ControlVideoStabilizationMode!, Java.Lang.Integer.ValueOf((int)ControlVideoStabilizationMode.On));
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    private static Stabilization PickStabilization(ICamera? camera)
    {
        if (camera is null) return default;

        try
        {
            if (camera.CameraInfo is not { } cameraInfo) return default;
            var info = Camera2CameraInfo.From(cameraInfo);
            bool optical = Contains(info.GetCameraCharacteristic(CameraCharacteristics.LensInfoAvailableOpticalStabilization!), (int)LensOpticalStabilizationMode.On);
            bool video = Contains(info.GetCameraCharacteristic(CameraCharacteristics.ControlAvailableVideoStabilizationModes!), (int)ControlVideoStabilizationMode.On);
            return new Stabilization(optical, video);
        }
        catch (Java.Lang.Exception)
        {
            return default;
        }
    }

    private static bool Contains(Java.Lang.Object? modes, int mode)
    {
        if (modes is null) return false;
        var values = JNIEnv.GetArray<int>(modes.Handle);
        return values is not null && values.Contains(mode);
    }

    private void ApplyTorch()
    {
        if (_camera is null || VirtualView is null || VirtualView.ScanMode) return;

        try
        {
            if (_camera.CameraInfo is { HasFlashUnit: true } && _camera.CameraControl is { } control)
                control.EnableTorch(VirtualView.Torch && !VirtualView.UseFrontCamera);
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    private void ApplyExposure()
    {
        if (_camera is null || VirtualView is null || VirtualView.ScanMode) return;

        try
        {
            var state = _camera.CameraInfo?.ExposureState;
            if (state is null || !state.IsExposureCompensationSupported || state.ExposureCompensationRange is not { } range) return;
            if (_camera.CameraControl is not { } control) return;

            double exposure = VirtualView.Exposure;
            int index = (int)Math.Round(exposure >= 0 ? exposure * Upper(range) : -exposure * Lower(range));
            control.SetExposureCompensationIndex(index);
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    private void ReportFeatures()
    {
        if (_camera is null || VirtualView is null || VirtualView.ScanMode) return;

        bool flash = false, exposure = false;
        try
        {
            flash = _camera.CameraInfo?.HasFlashUnit == true;
            exposure = _camera.CameraInfo?.ExposureState?.IsExposureCompensationSupported == true;
        }
        catch (Java.Lang.Exception)
        {
        }
        VirtualView.RaiseFeaturesChanged(new CameraFeatures(flash, exposure, VirtualView.UseFrontCamera));
    }

    private Range? PickFrameRate(ICamera? camera, int fps)
    {
        if (camera is null) return null;

        try
        {
            if (camera.CameraInfo?.SupportedFrameRateRanges is not System.Collections.IEnumerable supported) return null;

            var ranges = new List<Range>();
            foreach (var item in supported)
                if ((item as Range ?? (item as Java.Lang.Object)?.JavaCast<Range>()) is { } range)
                    ranges.Add(range);

            return ranges
                .Where(r => Upper(r) == fps)
                .OrderByDescending(Lower)
                .FirstOrDefault();
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }

    private static int Lower(Range range) => ((Java.Lang.Integer)range.Lower!).IntValue();

    private static int Upper(Range range) => ((Java.Lang.Integer)range.Upper!).IntValue();

    private void ApplyRotation()
    {
        if (PlatformView?.Display is not { } display) return;

        try
        {
            var rotation = (int)display.Rotation;
            if (_analysis is not null) _analysis.TargetRotation = rotation;
            if (_preview is not null) _preview.TargetRotation = rotation;
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    private void ApplyZoom()
    {
        if (_camera is null || VirtualView is null || VirtualView.ScanMode) return;

        try
        {
            _camera.CameraControl?.SetLinearZoom((float)VirtualView.Zoom);
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    internal void Pinch(float factor)
    {
        if (VirtualView is null || VirtualView.ScanMode) return;

        VirtualView.RaiseZoomChanged(VirtualView.Zoom + (factor - 1f) * 0.6);
        ApplyZoom();
    }

    internal void Focus(PreviewView view, float x, float y)
    {
        if (_camera is null || VirtualView?.ScanMode != false) return;

        try
        {
            if (view.MeteringPointFactory?.CreatePoint(x, y) is not { } point || _camera.CameraControl is not { } control) return;
            var action = new FocusMeteringAction.Builder(point)
                .SetAutoCancelDuration(3, TimeUnit.Seconds!)!
                .Build()!;
            control.StartFocusAndMetering(action);
            VirtualView.RaiseFocusTapped(x / Math.Max(1, view.Width), y / Math.Max(1, view.Height));
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    protected override void DisconnectHandler(PreviewView platformView)
    {
        _disconnected = true;
        VirtualView.RebindRequested -= Rebind;
        VirtualView.ZoomRequested -= ApplyZoom;
        VirtualView.TorchRequested -= ApplyTorch;
        VirtualView.ExposureRequested -= ApplyExposure;
        VirtualView.RotationRequested -= ApplyRotation;
        platformView.SetOnTouchListener(null);
        _provider?.UnbindAll();
        _analysis?.ClearAnalyzer();
        _analysisExecutor.Shutdown();
        base.DisconnectHandler(platformView);
    }

    private readonly record struct Stabilization(bool Optical, bool Video)
    {
        public bool Any => Optical || Video;
    }

    private sealed class FocusListener(CameraPreviewHandler handler, Android.Views.ScaleGestureDetector pinch)
        : Java.Lang.Object, Android.Views.View.IOnTouchListener
    {
        private bool _pinched;

        public bool OnTouch(Android.Views.View? view, Android.Views.MotionEvent? e)
        {
            if (e is null) return true;

            pinch.OnTouchEvent(e);
            if (e.PointerCount > 1 || pinch.IsInProgress)
                _pinched = true;

            if (e.ActionMasked == Android.Views.MotionEventActions.Up)
            {
                if (!_pinched && view is PreviewView preview)
                    handler.Focus(preview, e.GetX(), e.GetY());
                _pinched = false;
            }
            return true;
        }
    }

    private sealed class PinchListener(CameraPreviewHandler handler) : Android.Views.ScaleGestureDetector.SimpleOnScaleGestureListener
    {
        public override bool OnScale(Android.Views.ScaleGestureDetector detector)
        {
            handler.Pinch(detector.ScaleFactor);
            return true;
        }
    }
}
