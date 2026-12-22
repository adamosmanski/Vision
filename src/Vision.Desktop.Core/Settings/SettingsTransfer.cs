using System.IO.Compression;
using System.Reflection;
using System.Text.Json;

namespace Vision.Desktop.Core.Settings;

public sealed class SettingsTransferException(string message) : Exception(message);

public sealed record ImportResult(int Backgrounds, bool PortalImage);

public static class SettingsTransfer
{
    public const string Extension = ".vision";
    private const string SettingsEntry = "settings.json";
    private const string ManifestEntry = "vision-export.json";
    private const string BackgroundsFolder = "backgrounds/";
    private const string PortalFolder = "portal/";
    private const string ExportedPrefix = "vision-export:";
    private const long MaxEntryBytes = 512L * 1024 * 1024;
    private const int MaxEntries = 500;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private static readonly HashSet<string> LocalOnly =
    [
        nameof(AppSettings.SchemaVersion),
        nameof(AppSettings.PairedPhones),
        nameof(AppSettings.DeviceId),
        nameof(AppSettings.ApiToken),
        nameof(AppSettings.Window),
        nameof(AppSettings.LastRunVersion),
        nameof(AppSettings.LastUpdateCheck),
        nameof(AppSettings.SkippedVersion),
        nameof(AppSettings.SetupDone),
    ];

    private static IEnumerable<PropertyInfo> Transferable =>
        typeof(AppSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && !LocalOnly.Contains(p.Name));

    public static void Export(AppSettings settings, string path, string version)
    {
        var copy = new AppSettings();
        foreach (var property in Transferable)
            property.SetValue(copy, property.GetValue(settings));
        copy.PairedPhones = [];
        copy.ApiToken = null;
        copy.DeviceId = null;
        copy.Window = null;

        string temporary = path + ".tmp";
        using (var zip = ZipFile.Open(temporary, ZipArchiveMode.Create))
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(AppPaths.UserBackgrounds))
            {
                foreach (var file in Directory.EnumerateFiles(AppPaths.UserBackgrounds))
                {
                    string name = BackgroundsFolder + Path.GetFileName(file);
                    if (!used.Add(name)) continue;
                    zip.CreateEntryFromFile(file, name, CompressionLevel.Fastest);
                    if (string.Equals(settings.LastBackground, file, StringComparison.OrdinalIgnoreCase))
                        copy.LastBackground = ExportedPrefix + name;
                }
            }

            if (copy.LastBackground is { } last && Path.IsPathRooted(last) && !IsBuiltIn(last))
                copy.LastBackground = null;

            if (!string.IsNullOrEmpty(settings.PortalImage) && File.Exists(settings.PortalImage))
            {
                string name = PortalFolder + Path.GetFileName(settings.PortalImage);
                zip.CreateEntryFromFile(settings.PortalImage, name, CompressionLevel.Fastest);
                copy.PortalImage = ExportedPrefix + name;
            }
            else
            {
                copy.PortalImage = null;
            }

            WriteJson(zip, SettingsEntry, copy);
            WriteJson(zip, ManifestEntry, new Dictionary<string, object> { ["format"] = 1, ["version"] = version, ["created"] = DateTime.UtcNow });
        }

        if (File.Exists(path)) File.Delete(path);
        File.Move(temporary, path);
    }

    public static ImportResult Import(AppSettings settings, string path)
    {
        using var zip = ZipFile.OpenRead(path);
        if (zip.Entries.Count > MaxEntries || zip.GetEntry(ManifestEntry) is null || zip.GetEntry(SettingsEntry) is not { } settingsEntry)
            throw new SettingsTransferException("not a Vision settings file");

        AppSettings imported;
        using (var stream = settingsEntry.Open())
            imported = JsonSerializer.Deserialize<AppSettings>(stream) ?? throw new SettingsTransferException("empty settings");

        var extracted = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int backgrounds = 0;
        foreach (var entry in zip.Entries)
        {
            if (entry.Length > MaxEntryBytes) throw new SettingsTransferException("file too large: " + entry.Name);
            string? folder = entry.FullName.StartsWith(BackgroundsFolder, StringComparison.Ordinal) ? AppPaths.UserBackgrounds
                : entry.FullName.StartsWith(PortalFolder, StringComparison.Ordinal) ? Path.Combine(AppPaths.UserData, "Portal")
                : null;
            string name = Path.GetFileName(entry.FullName);
            if (folder is null || name.Length == 0 || name != entry.FullName[(entry.FullName.IndexOf('/') + 1)..]) continue;

            Directory.CreateDirectory(folder);
            string target = Path.Combine(folder, name);
            if (File.Exists(target) && new FileInfo(target).Length == entry.Length)
            {
                extracted[entry.FullName] = target;
                continue;
            }

            string stem = Path.GetFileNameWithoutExtension(name);
            string extension = Path.GetExtension(name);
            for (int n = 1; File.Exists(target); n++)
                target = Path.Combine(folder, $"{stem} ({n}){extension}");
            entry.ExtractToFile(target);
            extracted[entry.FullName] = target;
            if (folder == AppPaths.UserBackgrounds) backgrounds++;
        }

        foreach (var property in Transferable)
            property.SetValue(settings, property.GetValue(imported));

        settings.LastBackground = Resolve(imported.LastBackground, extracted);
        settings.PortalImage = Resolve(imported.PortalImage, extracted);
        settings.TeleportColors ??= new();
        settings.KeyColor ??= "green";
        if (settings.ApiEnabled && string.IsNullOrEmpty(settings.ApiToken))
            settings.ApiToken = Services.LocalApiServer.NewToken();
        settings.Save();

        return new ImportResult(backgrounds, settings.PortalImage is not null);
    }

    private static string? Resolve(string? value, Dictionary<string, string> extracted)
    {
        if (value is null || !value.StartsWith(ExportedPrefix, StringComparison.Ordinal)) return value is not null && Path.IsPathRooted(value) && !File.Exists(value) ? null : value;
        return extracted.GetValueOrDefault(value[ExportedPrefix.Length..]);
    }

    private static bool IsBuiltIn(string path) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(AppPaths.BuiltInBackgrounds), StringComparison.OrdinalIgnoreCase);

    private static void WriteJson<T>(ZipArchive zip, string name, T value)
    {
        using var stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
        JsonSerializer.Serialize(stream, value, Options);
    }
}
