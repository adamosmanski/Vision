using System.Windows;
using System.Windows.Threading;

using Vision.Desktop.Core;
using Vision.Desktop.Core.Diagnostics;
using Vision.Protocol.Diagnostics;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Windows.Localization;
using Vision.Desktop.Core.Settings;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Windows.Services;

namespace Vision.Desktop.Windows;

public partial class App : Application
{
    private SingleInstance? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        AppRestart.WaitForPrevious(e.Args);
        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            Environment.Exit(0);
            return;
        }
        _instance.ActivationRequested += () => Dispatcher.BeginInvoke(() => (MainWindow as Views.MainWindow)?.ShowFromTray());

        AppLog.Initialize(AppPaths.Logs, "Vision for Windows", AppPaths.Version);
        CrashHandler.Install();
        DispatcherUnhandledException += OnUnexpectedError;

        var settings = AppSettings.Load();
        Core.Video.OutputFormat.Configure(settings.OutputHeight, settings.OutputFrameRate);
        AppLog.Info($"Output {Core.Video.OutputFormat.Width}x{Core.Video.OutputFormat.Height} at {Core.Video.OutputFormat.FrameRate} fps");
        Loc.Initialize(settings.Language);
        ThemeManager.Apply((AppTheme)settings.Theme);
        base.OnStartup(e);
    }

    private void OnUnexpectedError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        bool keep = CrashHandler.CanKeepRunning(e.Exception);
        string text = Loc.T(keep ? "Crash.Recovered" : "Crash.Closing", e.Exception.Message, AppLog.Folder ?? AppPaths.Logs);
        System.Windows.MessageBox.Show(text, "Vision", MessageBoxButton.OK, keep ? MessageBoxImage.Warning : MessageBoxImage.Error);
        e.Handled = keep;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLog.Info("Vision closed");
        _instance?.Dispose();
        base.OnExit(e);
    }
}
