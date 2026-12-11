using Android.Runtime;
using AndroidX.Camera.Core;
using AndroidX.Camera.Lifecycle;
using AndroidX.Camera.View;
using AndroidX.Core.Content;
using AndroidX.Lifecycle;
using Java.Util.Concurrent;
using Microsoft.Maui.Handlers;
using AndroidX.Camera.Core.ResolutionSelector;

using Vision.Mobile.Camera;

namespace Vision.Mobile.Platforms.Camera;

public class CameraPreviewHandler : ViewHandler<CameraPreview, PreviewView>
{
    private ProcessCameraProvider? _provider;
    private Preview? _preview;
    private ImageAnalysis? _analysis;
    private readonly IExecutorService _analysisExecutor = Executors.NewSingleThreadExecutor()!;
    private bool _disconnected;

    public CameraPreviewHandler() : base(ViewHandler.ViewMapper) { }

    protected override PreviewView CreatePlatformView()
        => new PreviewView(MauiContext!.Context!);

    protected override void ConnectHandler(PreviewView platformView)
    {
        base.ConnectHandler(platformView);
        VirtualView.RebindRequested += Bind;

        var context = MauiContext!.Context!;
        var executor = ContextCompat.GetMainExecutor(context);
        var future = ProcessCameraProvider.GetInstance(context);

        future.AddListener(new Java.Lang.Runnable(() =>
        {
            if (_disconnected) return;

            _provider = future.Get()!.JavaCast<ProcessCameraProvider>()!;

            _preview = new Preview.Builder().Build()!.JavaCast<Preview>()!;
            _preview.SetSurfaceProvider(executor, platformView.SurfaceProvider);

            Bind();
        }), executor);
    }

    private ImageAnalysis CreateAnalysis()
    {
        var (w, h) = (CameraSettings.Resolution.Width, CameraSettings.Resolution.Height);

        var resolution = new ResolutionSelector.Builder()
            .SetResolutionStrategy(new ResolutionStrategy(
                new Android.Util.Size(w, h),
                ResolutionStrategy.FallbackRuleClosestHigherThenLower))!
            .Build()!;

        var analysis = new ImageAnalysis.Builder()
            .SetResolutionSelector(resolution)!
            .SetBackpressureStrategy(ImageAnalysis.StrategyKeepOnlyLatest)!
            .Build()!.JavaCast<ImageAnalysis>()!;

        analysis.SetAnalyzer(
            _analysisExecutor,
            new FrameAnalyzer((jpeg, rotation) => VirtualView?.RaiseFrameReady(jpeg, rotation)));

        return analysis;
    }

    private void Bind()
    {
        if (_disconnected || _provider is null || _preview is null || VirtualView is null) return;

        var selector = VirtualView.UseFrontCamera
            ? CameraSelector.DefaultFrontCamera!
            : CameraSelector.DefaultBackCamera!;

        _analysis = CreateAnalysis();

        _provider.UnbindAll();
        _provider.BindToLifecycle(
            (ILifecycleOwner)Platform.CurrentActivity!, selector, _preview, _analysis);
    }

    protected override void DisconnectHandler(PreviewView platformView)
    {
        // Zwalnia aparat: po rozłączeniu telefon przestaje go używać.
        _disconnected = true;
        VirtualView.RebindRequested -= Bind;
        _provider?.UnbindAll();
        _analysis?.ClearAnalyzer();
        _analysisExecutor.Shutdown();
        base.DisconnectHandler(platformView);
    }
}
