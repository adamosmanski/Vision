using System.IO;
using System.Text.Json;

namespace Vision.Desktop.Core.Settings;

public sealed class AppSettings
{
    public const int CurrentSchema = 2;
    private static readonly Lock SaveLock = new();
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private const int SaveDelayMs = 400;
    private Timer? _saveTimer;

    public int SchemaVersion { get; set; }

    public string? LastBackground { get; set; }

    public bool UsedBackgrounds { get; set; }

    public string? TeleportStyle { get; set; }

    public string? TeleportColor { get; set; }

    public Dictionary<string, string> TeleportColors { get; set; } = new();

    public bool TeleportRandom { get; set; }

    public string? PortalImage { get; set; }

    public bool GestureTeleportEnabled { get; set; }

    public int TeleportGesture { get; set; }

    public string? LastSource { get; set; }

    public bool MirrorCameras { get; set; } = true;

    public bool MirrorPhone { get; set; }

    public bool StartMinimized { get; set; }

    public bool MinimizeToTray { get; set; } = true;

    public bool GlobalTeleportHotkey { get; set; } = true;

    public string? TeleportHotkey { get; set; }

    public string? PrivacyHotkey { get; set; }

    public int PrivacyMode { get; set; }

    public string? BreakMessage { get; set; }

    public bool AutoAway { get; set; }

    public int AutoAwaySeconds { get; set; } = 10;

    public bool StartWithCurtain { get; set; }

    public bool CurtainOnLock { get; set; } = true;

    public bool NotifyCameraUse { get; set; } = true;

    public int SkinSmoothing { get; set; }

    public bool LowLight { get; set; }

    public int ColorFilter { get; set; }

    public int ColorFilterStrength { get; set; } = 100;

    public List<SettingsProfile> Profiles { get; set; } = [];

    public string? ActiveProfile { get; set; }

    public int OutputHeight { get; set; } = 720;

    public int OutputFrameRate { get; set; } = 30;

    public bool ApiEnabled { get; set; }

    public int ApiPort { get; set; } = 5005;

    public string? ApiToken { get; set; }

    public bool SetupDone { get; set; }

    public bool RememberSession { get; set; } = true;

    public bool UseGpu { get; set; } = true;

    public string? Language { get; set; }

    public string? LastRunVersion { get; set; }

    public int BlurStrength { get; set; } = 60;

    public bool PortraitBlur { get; set; } = true;

    public bool WatermarkEnabled { get; set; }

    public int WatermarkCorner { get; set; } = 3;

    public int WatermarkSize { get; set; } = 14;

    public int WatermarkOpacity { get; set; } = 70;

    public string? WatermarkImage { get; set; }

    public string KeyColor { get; set; } = "green";

    public int EdgeSmoothing { get; set; }

    public int MaskFill { get; set; } = 50;

    public bool SpoutEnabled { get; set; }

    public bool AutoAdjust { get; set; }

    public int Brightness { get; set; }

    public int Contrast { get; set; }

    public int WhiteBalance { get; set; }

    public bool AutoFrame { get; set; }

    public int Zoom { get; set; } = 100;

    public int PanX { get; set; }

    public int PanY { get; set; }

    public int UpdateMode { get; set; }

    public DateTime? LastUpdateCheck { get; set; }

    public string? SkippedVersion { get; set; }

    public string? DeviceId { get; set; }

    public List<PairedPhone> PairedPhones { get; set; } = [];

    public bool UsbEnabled { get; set; } = true;

    public int Theme { get; set; }

    public WindowPlacement? Window { get; set; }

    public string? LastPanel { get; set; }

    public static AppSettings Load()
    {
        var settings = Read(AppPaths.SettingsFile) ?? Read(BackupFile) ?? new AppSettings();
        settings.Upgrade();
        return settings;
    }

    private static string BackupFile => AppPaths.SettingsFile + ".bak";

    private static string TemporaryFile => AppPaths.SettingsFile + ".tmp";

    private static AppSettings? Read(string file)
    {
        try
        {
            if (!File.Exists(file)) return null;
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(file));
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Upgrade()
    {
        TeleportColors ??= new();
        PairedPhones ??= [];
        Profiles ??= [];
        SchemaVersion = CurrentSchema;
    }

    public void SaveClean()
    {
        Save();
        Save();
    }

    public void SaveSoon()
    {
        var context = SynchronizationContext.Current;
        lock (SaveLock)
        {
            _saveTimer?.Dispose();
            _saveTimer = new Timer(_ =>
            {
                if (context is null)
                    Save();
                else
                    context.Post(_ => Save(), null);
            }, null, SaveDelayMs, Timeout.Infinite);
        }
    }

    public void FlushPendingSave()
    {
        bool pending;
        lock (SaveLock)
            pending = _saveTimer is not null;
        if (pending)
            Save();
    }

    public void Save()
    {
        lock (SaveLock)
        {
            _saveTimer?.Dispose();
            _saveTimer = null;
            try
            {
                Directory.CreateDirectory(AppPaths.UserData);
                using (var stream = new FileStream(TemporaryFile, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, this, Options);
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(AppPaths.SettingsFile))
                    File.Replace(TemporaryFile, AppPaths.SettingsFile, BackupFile, ignoreMetadataErrors: true);
                else
                    File.Move(TemporaryFile, AppPaths.SettingsFile);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
            }
        }
    }
}