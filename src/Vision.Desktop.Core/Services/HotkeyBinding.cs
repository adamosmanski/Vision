namespace Vision.Desktop.Core.Services;

public enum HotkeyAction
{
    Teleport = 0,
    Privacy = 1,
}

public sealed record HotkeyBinding(bool Control, bool Alt, bool Shift, bool Meta, string Key)
{
    public bool HasModifier => Control || Alt || Shift || Meta;

    public static HotkeyBinding? Create(bool control, bool alt, bool shift, bool meta, string keyName)
    {
        string? key = NormalizeKey(keyName);
        if (key is null) return null;
        var binding = new HotkeyBinding(control, alt, shift, meta, key);
        return binding.HasModifier ? binding : null;
    }

    public static bool TryParse(string? text, out HotkeyBinding binding)
    {
        binding = null!;
        if (string.IsNullOrWhiteSpace(text)) return false;

        bool control = false, alt = false, shift = false, meta = false;
        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2) return false;

        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl" or "control": control = true; break;
                case "alt" or "option": alt = true; break;
                case "shift": shift = true; break;
                case "win" or "super" or "meta" or "cmd" or "command": meta = true; break;
                default: return false;
            }
        }

        if (Create(control, alt, shift, meta, parts[^1]) is not { } created) return false;
        binding = created;
        return true;
    }

    public string Format()
    {
        var parts = new List<string>(5);
        if (Control) parts.Add("Ctrl");
        if (Alt) parts.Add(OperatingSystem.IsMacOS() ? "Option" : "Alt");
        if (Shift) parts.Add("Shift");
        if (Meta) parts.Add(OperatingSystem.IsWindows() ? "Win" : OperatingSystem.IsMacOS() ? "Cmd" : "Super");
        parts.Add(Key);
        return string.Join("+", parts);
    }

    public string Serialize()
    {
        var parts = new List<string>(5);
        if (Control) parts.Add("Ctrl");
        if (Alt) parts.Add("Alt");
        if (Shift) parts.Add("Shift");
        if (Meta) parts.Add("Meta");
        parts.Add(Key);
        return string.Join("+", parts);
    }

    public override string ToString() => Format();

    public int? WindowsVirtualKey => Key switch
    {
        [var c] when c is >= 'A' and <= 'Z' or >= '0' and <= '9' => c,
        _ when FunctionNumber is { } n => 0x6F + n,
        _ => null,
    };

    public ulong? X11Keysym => Key switch
    {
        [var c] when c is >= 'A' and <= 'Z' => (ulong)char.ToLowerInvariant(c),
        [var c] when c is >= '0' and <= '9' => c,
        _ when FunctionNumber is { } n => 0xFFBDUL + (ulong)n,
        _ => null,
    };

    private int? FunctionNumber =>
        Key.Length > 1 && Key[0] == 'F' && int.TryParse(Key.AsSpan(1), out int n) && n is >= 1 and <= 12 ? n : null;

    private static string? NormalizeKey(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string key = name.Trim().ToUpperInvariant();
        if (key.Length == 2 && key[0] == 'D' && char.IsAsciiDigit(key[1]))
            key = key[1..];
        if (key.StartsWith("NUMPAD", StringComparison.Ordinal) && key.Length == 7 && char.IsAsciiDigit(key[6]))
            key = key[6..];

        if (key.Length == 1 && (char.IsAsciiLetterUpper(key[0]) || char.IsAsciiDigit(key[0])))
            return key;
        if (key.Length > 1 && key[0] == 'F' && int.TryParse(key.AsSpan(1), out int n) && n is >= 1 and <= 12)
            return "F" + n;
        return null;
    }
}
