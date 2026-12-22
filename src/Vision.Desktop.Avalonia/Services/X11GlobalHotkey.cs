using System.Runtime.InteropServices;

using Vision.Desktop.Core.Services;

namespace Vision.Desktop.Avalonia.Services;

public sealed partial class X11GlobalHotkey : IGlobalHotkey
{
    private const string LibX11 = "libX11.so.6";
    private const int KeyPress = 2;
    private const int GrabModeAsync = 1;
    private const uint ShiftMask = 1 << 0;
    private const uint LockMask = 1 << 1;
    private const uint ControlMask = 1 << 2;
    private const uint Mod1Mask = 1 << 3;
    private const uint Mod2Mask = 1 << 4;
    private const uint Mod4Mask = 1 << 6;
    private const uint RelevantModifiers = ShiftMask | ControlMask | Mod1Mask | Mod4Mask;
    private const int StateOffset = 80;
    private const int KeycodeOffset = 84;

    private static readonly uint[] IgnoredModifiers = [0, LockMask, Mod2Mask, LockMask | Mod2Mask];
    private static readonly XErrorHandler IgnoreErrors = (_, _) => 0;

    private readonly CancellationTokenSource _stop = new();
    private Thread? _thread;
    private CancellationTokenSource _run = new();
    private volatile bool _failed;

    public event Action<HotkeyAction>? Pressed;

    public IReadOnlyList<HotkeyAction> Apply(IReadOnlyDictionary<HotkeyAction, HotkeyBinding> bindings)
    {
        Stop();
        if (bindings.Count == 0) return [];

        var failed = bindings.Where(b => b.Value.X11Keysym is null).Select(b => b.Key).ToList();
        var usable = bindings.Where(b => b.Value.X11Keysym is not null).ToList();
        if (usable.Count == 0) return failed;
        if (Environment.GetEnvironmentVariable("DISPLAY") is null) return [.. bindings.Keys];

        _failed = false;
        _run = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        var token = _run.Token;
        var ready = new ManualResetEventSlim();
        _thread = new Thread(() => Run(usable, ready, token)) { IsBackground = true, Name = "X11 hotkey" };
        _thread.Start();
        ready.Wait(TimeSpan.FromSeconds(2));
        return _failed ? [.. bindings.Keys] : failed;
    }

    private static uint Modifiers(HotkeyBinding binding) =>
        (binding.Control ? ControlMask : 0) | (binding.Alt ? Mod1Mask : 0) | (binding.Shift ? ShiftMask : 0) | (binding.Meta ? Mod4Mask : 0);

    private void Run(List<KeyValuePair<HotkeyAction, HotkeyBinding>> bindings, ManualResetEventSlim ready, CancellationToken token)
    {
        nint display = 0;
        try
        {
            display = XOpenDisplay(0);
            if (display == 0)
            {
                _failed = true;
                return;
            }

            XSetErrorHandler(IgnoreErrors);
            var root = XDefaultRootWindow(display);
            var grabs = bindings
                .Select(b => (Action: b.Key, Keycode: XKeysymToKeycode(display, b.Value.X11Keysym!.Value), Modifiers: Modifiers(b.Value)))
                .Where(g => g.Keycode != 0)
                .ToList();
            foreach (var grab in grabs)
                foreach (var extra in IgnoredModifiers)
                    XGrabKey(display, grab.Keycode, grab.Modifiers | extra, root, 0, GrabModeAsync, GrabModeAsync);
            XSync(display, 0);
            ready.Set();

            var buffer = new byte[192];
            while (!token.IsCancellationRequested)
            {
                if (XPending(display) == 0)
                {
                    Thread.Sleep(30);
                    continue;
                }

                XNextEvent(display, buffer);
                if (BitConverter.ToInt32(buffer, 0) != KeyPress) continue;

                uint state = BitConverter.ToUInt32(buffer, StateOffset) & RelevantModifiers;
                int keycode = (int)BitConverter.ToUInt32(buffer, KeycodeOffset);
                foreach (var grab in grabs)
                    if (grab.Keycode == keycode && grab.Modifiers == state)
                        Pressed?.Invoke(grab.Action);
            }

            foreach (var grab in grabs)
                foreach (var extra in IgnoredModifiers)
                    XUngrabKey(display, grab.Keycode, grab.Modifiers | extra, root);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            _failed = true;
        }
        finally
        {
            ready.Set();
            if (display != 0)
                XCloseDisplay(display);
        }
    }

    private void Stop()
    {
        if (_thread is null) return;
        _run.Cancel();
        _thread.Join(TimeSpan.FromSeconds(1));
        _thread = null;
        _run.Dispose();
    }

    public void Dispose()
    {
        Stop();
        _stop.Cancel();
        _stop.Dispose();
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int XErrorHandler(nint display, nint error);

    [DllImport(LibX11)]
    private static extern nint XOpenDisplay(nint name);

    [DllImport(LibX11)]
    private static extern int XCloseDisplay(nint display);

    [DllImport(LibX11)]
    private static extern nint XDefaultRootWindow(nint display);

    [DllImport(LibX11)]
    private static extern int XKeysymToKeycode(nint display, ulong keysym);

    [DllImport(LibX11)]
    private static extern int XGrabKey(nint display, int keycode, uint modifiers, nint window, int ownerEvents, int pointerMode, int keyboardMode);

    [DllImport(LibX11)]
    private static extern int XUngrabKey(nint display, int keycode, uint modifiers, nint window);

    [DllImport(LibX11)]
    private static extern int XPending(nint display);

    [DllImport(LibX11)]
    private static extern int XNextEvent(nint display, byte[] eventBuffer);

    [DllImport(LibX11)]
    private static extern int XSync(nint display, int discard);

    [DllImport(LibX11)]
    private static extern nint XSetErrorHandler(XErrorHandler handler);
}
