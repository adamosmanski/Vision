using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

using Vision.Desktop.Core.Services;

namespace Vision.Desktop.Windows.Services;

public sealed partial class GlobalHotkey : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int BaseId = 0x5649;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;

    private readonly nint _handle;
    private readonly HwndSource _source;
    private readonly List<int> _registered = [];

    public GlobalHotkey(Window window)
    {
        _handle = new WindowInteropHelper(window).EnsureHandle();
        _source = HwndSource.FromHwnd(_handle);
        _source.AddHook(Hook);
    }

    public event Action<HotkeyAction>? Pressed;

    public IReadOnlyList<HotkeyAction> Apply(IReadOnlyDictionary<HotkeyAction, HotkeyBinding> bindings)
    {
        UnregisterAll();
        var failed = new List<HotkeyAction>();
        foreach (var (action, binding) in bindings)
        {
            int id = BaseId + (int)action;
            if (binding.WindowsVirtualKey is { } key && RegisterHotKey(_handle, id, Modifiers(binding) | ModNoRepeat, (uint)key))
                _registered.Add(id);
            else
                failed.Add(action);
        }
        return failed;
    }

    private static uint Modifiers(HotkeyBinding binding) =>
        (binding.Control ? ModControl : 0) | (binding.Alt ? ModAlt : 0) | (binding.Shift ? ModShift : 0) | (binding.Meta ? ModWin : 0);

    private nint Hook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == WmHotkey && _registered.Contains((int)wParam))
        {
            Pressed?.Invoke((HotkeyAction)((int)wParam - BaseId));
            handled = true;
        }
        return 0;
    }

    private void UnregisterAll()
    {
        foreach (int id in _registered)
            UnregisterHotKey(_handle, id);
        _registered.Clear();
    }

    public void Dispose()
    {
        UnregisterAll();
        _source.RemoveHook(Hook);
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(nint hWnd, int id);
}
