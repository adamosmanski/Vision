using System.Text.Json;

namespace Vision.Desktop.Core.Settings;

public sealed class SettingsProfile
{
    public string Name { get; set; } = string.Empty;

    public Dictionary<string, JsonElement> Values { get; set; } = new();
}
