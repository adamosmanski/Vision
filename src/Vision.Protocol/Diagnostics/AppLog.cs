using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Channels;

namespace Vision.Protocol.Diagnostics;

public enum LogLevel
{
    Info,
    Warning,
    Error,
    Fatal,
}

public static class AppLog
{
    public const string FileName = "vision.log";
    public const long MaxFileBytes = 512 * 1024;
    public const int KeptFiles = 3;
    private const int QueueLimit = 1000;
    private const int MaxDetailChars = 8000;
    private const int MaxRemembered = 256;
    private static readonly TimeSpan RepeatWindow = TimeSpan.FromSeconds(60);

    private static readonly Channel<string> Queue = Channel.CreateBounded<string>(
        new BoundedChannelOptions(QueueLimit) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private static readonly Lock StateGate = new();
    private static readonly Lock FileGate = new();
    private static readonly Dictionary<string, Seen> Recent = new();
    private static string? _directory;
    private static Task? _writer;

    public static string? Folder => _directory;

    public static string? CurrentFile => _directory is null ? null : Path.Combine(_directory, FileName);

    public static void Initialize(string directory, string application, string version)
    {
        lock (StateGate)
        {
            if (_writer is not null) return;
            try
            {
                Directory.CreateDirectory(directory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return;
            }
            _directory = directory;
            _writer = Task.Run(WriteLoopAsync);
        }

        Info($"{application} {version} started on {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture}), .NET {Environment.Version}");
    }

    public static void Info(string message) => Write(LogLevel.Info, message, null);

    public static void Warn(string message, Exception? exception = null) => Write(LogLevel.Warning, message, exception);

    public static void Error(string message, Exception? exception = null) => Write(LogLevel.Error, message, exception);

    public static void Fatal(string message, Exception? exception)
    {
        if (_directory is null) return;
        Append(Format(LogLevel.Fatal, message, exception, 0));
    }

    public static void Write(LogLevel level, string message, Exception? exception)
    {
        if (_directory is null) return;

        string key = $"{(int)level}|{message}|{exception?.GetType().FullName}";
        var now = DateTime.UtcNow;
        int suppressed;
        lock (StateGate)
        {
            if (Recent.TryGetValue(key, out var seen) && now - seen.Last < RepeatWindow)
            {
                Recent[key] = seen with { Suppressed = seen.Suppressed + 1 };
                return;
            }

            suppressed = seen.Suppressed;
            Recent[key] = new Seen(now, 0);
            if (Recent.Count > MaxRemembered)
                Forget(now);
        }

        Queue.Writer.TryWrite(Format(level, message, exception, suppressed));
    }

    public static string ReadRecent(int maxChars = 64 * 1024)
    {
        if (CurrentFile is not { } path) return string.Empty;
        lock (FileGate)
        {
            try
            {
                if (!File.Exists(path)) return string.Empty;
                string text = File.ReadAllText(path);
                return text.Length <= maxChars ? text : text[^maxChars..];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return string.Empty;
            }
        }
    }

    private static void Forget(DateTime now)
    {
        foreach (var key in Recent.Where(pair => now - pair.Value.Last >= RepeatWindow).Select(pair => pair.Key).ToList())
            Recent.Remove(key);
        if (Recent.Count > MaxRemembered)
            Recent.Clear();
    }

    private static string Format(LogLevel level, string message, Exception? exception, int suppressed)
    {
        var text = new StringBuilder(128);
        text.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
            .Append(' ')
            .Append(level switch
            {
                LogLevel.Info => "INFO ",
                LogLevel.Warning => "WARN ",
                LogLevel.Error => "ERROR",
                _ => "FATAL",
            })
            .Append(' ')
            .Append(message.ReplaceLineEndings(" "));
        if (suppressed > 0)
            text.Append(" (").Append(suppressed).Append(" similar entries skipped)");
        if (exception is not null)
        {
            string details = exception.ToString();
            if (details.Length > MaxDetailChars)
                details = details[..MaxDetailChars] + " ...";
            text.AppendLine().Append("    ").Append(details.ReplaceLineEndings(Environment.NewLine + "    "));
        }
        return text.ToString();
    }

    private static async Task WriteLoopAsync()
    {
        await foreach (var line in Queue.Reader.ReadAllAsync())
            Append(line);
    }

    private static void Append(string line)
    {
        if (CurrentFile is not { } path) return;
        lock (FileGate)
        {
            try
            {
                var info = new FileInfo(path);
                if (info.Exists && info.Length + line.Length > MaxFileBytes)
                    Rotate(path);
                File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static void Rotate(string path)
    {
        string Numbered(int index) => Path.Combine(Path.GetDirectoryName(path)!, $"vision.{index}.log");

        string oldest = Numbered(KeptFiles - 1);
        if (File.Exists(oldest))
            File.Delete(oldest);
        for (int index = KeptFiles - 2; index >= 1; index--)
        {
            string from = Numbered(index);
            if (File.Exists(from))
                File.Move(from, Numbered(index + 1), overwrite: true);
        }
        File.Move(path, Numbered(1), overwrite: true);
    }

    private readonly record struct Seen(DateTime Last, int Suppressed);
}
