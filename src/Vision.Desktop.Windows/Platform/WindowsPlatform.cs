using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Windows.Localization;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Windows.Services;
using Vision.Desktop.Core.Sources;
using Vision.Desktop.Windows.Sources;
using Vision.Desktop.Core.VirtualCam;
using Vision.Desktop.Windows.VirtualCam;
using Vision.Desktop.Core.Platform;
using Vision.Desktop.Core.Settings;
using Vision.Protocol;

namespace Vision.Desktop.Windows.Platform;

public sealed class WindowsPlatform : IDesktopPlatform
{
    private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;

    public IPreviewSurface Preview { get; } = new WpfPreviewSurface();

    public IFilePickerService FilePicker { get; } = new FilePickerService();

    public ISecretStore Secrets { get; } = new FileSecretStore(
        data => ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser),
        data => ProtectedData.Unprotect(data, Entropy, DataProtectionScope.CurrentUser));

    private static readonly byte[] Entropy = "Vision.PairingKeys"u8.ToArray();

    public bool IsStartupEnabled => StartupService.IsEnabled;

    public HotkeyBinding DefaultHotkey(HotkeyAction action) =>
        new(Control: true, Alt: true, Shift: false, Meta: false, Key: action == HotkeyAction.Teleport ? "T" : "P");

    public bool CanCustomizeHotkeys => true;

    public IReadOnlyList<int> FramePorts { get; } = [Ports.Frames];

    public bool RetryVirtualCamera => false;

    public void Post(Action action) => _dispatcher.BeginInvoke(action);

    public Task<IReadOnlyList<CameraInfo>> FindCamerasAsync() => LocalCamera.FindAllAsync();

    public ICameraSource CreateCamera() => new LocalCamera();

    public IVirtualCamera CreateVirtualCamera() => new VisionCamera();

    public bool SupportsSpout => true;

    public IFrameSender CreateSpoutSender() => new SpoutSender("Vision");

    public string DescribeVirtualCameraError(Exception error) => error is DllNotFoundException
        ? Loc.T("VirtualCam.Missing")
        : Loc.T("VirtualCam.Error", error.Message);

    public byte[] RenderCard(string title, string? subtitle, int width, int height) =>
        CardRenderer.Render(title, subtitle, width, height);

    public object CreateColorBrush(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    public void SetStartupEnabled(bool enabled) => StartupService.SetEnabled(enabled);

    public void ApplyTheme(AppTheme mode) => ThemeManager.Apply(mode);

    public bool IsDarkTheme => ThemeManager.IsDark;

    public event Action? ThemeChanged
    {
        add => ThemeManager.Changed += value;
        remove => ThemeManager.Changed -= value;
    }

    private Action<bool>? _sessionLockChanged;

    public bool SupportsSessionLock => true;

    public event Action<bool>? SessionLockChanged
    {
        add
        {
            if (_sessionLockChanged is null)
                Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;
            _sessionLockChanged += value;
        }
        remove
        {
            _sessionLockChanged -= value;
            if (_sessionLockChanged is null)
                Microsoft.Win32.SystemEvents.SessionSwitch -= OnSessionSwitch;
        }
    }

    private void OnSessionSwitch(object? sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock)
            _sessionLockChanged?.Invoke(true);
        else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock)
            _sessionLockChanged?.Invoke(false);
    }
}
