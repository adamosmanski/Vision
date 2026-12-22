using Vision.Desktop.Core.Services;

namespace Vision.Desktop.Avalonia.Services;

public interface IGlobalHotkey : IDisposable
{
    event Action<HotkeyAction>? Pressed;

    IReadOnlyList<HotkeyAction> Apply(IReadOnlyDictionary<HotkeyAction, HotkeyBinding> bindings);
}
