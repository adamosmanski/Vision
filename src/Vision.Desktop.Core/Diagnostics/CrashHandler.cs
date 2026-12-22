using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.Diagnostics;

public static class CrashHandler
{
    private const int MaxErrorsInWindow = 3;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(30);
    private static readonly Queue<DateTime> Recent = new();
    private static readonly Lock Gate = new();
    private static bool _installed;

    public static void Install()
    {
        if (_installed) return;
        _installed = true;

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            AppLog.Fatal(e.IsTerminating ? "Unhandled exception, the app is closing" : "Unhandled exception", e.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLog.Error("Unobserved task exception", e.Exception);
            e.SetObserved();
        };
    }

    public static bool CanKeepRunning(Exception exception)
    {
        AppLog.Error("Unexpected error on the UI thread", exception);
        lock (Gate)
        {
            var now = DateTime.UtcNow;
            Recent.Enqueue(now);
            while (Recent.Count > 0 && now - Recent.Peek() > Window)
                Recent.Dequeue();
            bool keep = Recent.Count <= MaxErrorsInWindow;
            if (!keep)
                AppLog.Fatal("Too many errors in a short time, the app is closing", null);
            return keep;
        }
    }
}
