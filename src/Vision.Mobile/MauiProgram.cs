using Microsoft.Extensions.Logging;

using Vision.Protocol.Diagnostics;
#if ANDROID
using Vision.Mobile.Camera;
using Vision.Mobile.Platforms.Camera;
#endif
namespace Vision.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        AppLog.Initialize(Path.Combine(FileSystem.AppDataDirectory, "logs"), "Vision for Android", AppInfo.Current.VersionString);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => AppLog.Fatal("Unhandled exception", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLog.Error("Unobserved task exception", e.Exception);
            e.SetObserved();
        };
#if ANDROID
        Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) => AppLog.Fatal("Unhandled Android exception", e.Exception);
#endif

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if ANDROID
        VideoEncoding.IsSupported = H264Encoder.CheckSupport();
        AppLog.Info("H.264 encoder: " + (VideoEncoding.IsSupported ? "available" : "not available"));

        builder.ConfigureMauiHandlers(handlers =>
            handlers.AddHandler<CameraPreview, CameraPreviewHandler>());
#endif

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
