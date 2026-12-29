using System.Diagnostics;
using System.IO;

using Microsoft.Win32;

namespace Vision.Desktop.Windows.VirtualCam;

internal static class CameraUsers
{
    private const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam";
    private static readonly string? OwnPath = Environment.ProcessPath;
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase);

    public static List<string> Active()
    {
        var result = new List<string>();
        Read(Registry.CurrentUser, result);
        Read(Registry.LocalMachine, result);
        return result;
    }

    private static void Read(RegistryKey root, List<string> result)
    {
        try
        {
            using var store = root.OpenSubKey(Store);
            if (store is null) return;

            using (var desktop = store.OpenSubKey("NonPackaged"))
            {
                if (desktop is not null)
                {
                    foreach (string name in desktop.GetSubKeyNames())
                    {
                        string path = name.Replace('#', '\\');
                        if (OwnPath is not null && path.Equals(OwnPath, StringComparison.OrdinalIgnoreCase)) continue;
                        if (InUse(desktop, name)) Add(result, DesktopName(path));
                    }
                }
            }

            foreach (string name in store.GetSubKeyNames())
            {
                if (name.Equals("NonPackaged", StringComparison.OrdinalIgnoreCase)) continue;
                if (InUse(store, name)) Add(result, PackageName(name));
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
        }
    }

    private static bool InUse(RegistryKey parent, string name)
    {
        using var key = parent.OpenSubKey(name);
        if (key is null) return false;
        long start = Number(key.GetValue("LastUsedTimeStart"));
        long stop = key.GetValue("LastUsedTimeStop") is { } value ? Number(value) : -1;
        return start > 0 && stop == 0;
    }

    private static long Number(object? value) => value switch
    {
        long number => number,
        int number => number,
        byte[] { Length: 8 } bytes => BitConverter.ToInt64(bytes),
        _ => 0,
    };

    private static void Add(List<string> result, string name)
    {
        if (name.Length > 0 && !result.Contains(name, StringComparer.OrdinalIgnoreCase))
            result.Add(name);
    }

    private static string DesktopName(string path)
    {
        lock (Names)
        {
            if (Names.TryGetValue(path, out var cached)) return cached;
            string name = Path.GetFileNameWithoutExtension(path);
            try
            {
                if (File.Exists(path))
                {
                    var info = FileVersionInfo.GetVersionInfo(path);
                    if (!string.IsNullOrWhiteSpace(info.FileDescription)) name = info.FileDescription.Trim();
                    else if (!string.IsNullOrWhiteSpace(info.ProductName)) name = info.ProductName.Trim();
                }
            }
            catch (IOException)
            {
            }
            Names[path] = name;
            return name;
        }
    }

    private static string PackageName(string family)
    {
        string name = family.Split('_')[0];
        int dot = name.LastIndexOf('.');
        return dot >= 0 && dot < name.Length - 1 ? name[(dot + 1)..] : name;
    }
}
