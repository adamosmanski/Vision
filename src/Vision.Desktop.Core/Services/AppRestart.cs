using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.Services;

public static class AppRestart
{
    private const string Argument = "--restart-after";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);

    public static bool TryStart()
    {
        string? path = OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("APPIMAGE") is { Length: > 0 } appImage
            ? appImage
            : Environment.ProcessPath;
        if (string.IsNullOrEmpty(path)) return false;

        var info = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
        if (Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        info.ArgumentList.Add(Argument);
        info.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));

        try
        {
            using var process = Process.Start(info);
            AppLog.Info("Restarting Vision");
            return process is not null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            AppLog.Warn("Vision could not restart itself", ex);
            return false;
        }
    }

    public static void WaitForPrevious(IReadOnlyList<string> args)
    {
        int index = args.ToList().IndexOf(Argument);
        if (index < 0 || index + 1 >= args.Count) return;
        if (!int.TryParse(args[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int pid)) return;

        try
        {
            using var previous = Process.GetProcessById(pid);
            previous.WaitForExit(WaitLimit);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
        }
    }
}
