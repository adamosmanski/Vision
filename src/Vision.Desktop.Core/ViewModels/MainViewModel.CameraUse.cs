using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    private const string UnknownCameraApp = "";
    private static readonly TimeSpan UnknownAppDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CameraUseGrace = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan RenameWindow = TimeSpan.FromSeconds(10);

    private readonly Dictionary<string, CameraUse> _openCameraUses = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _cameraAppSeen = new(StringComparer.OrdinalIgnoreCase);
    private DateTime? _unknownCameraUseSince;

    public event Action<string, string>? NotificationRequested;

    public bool SupportsCameraUseTracking => _platform.SupportsSessionLock;

    public bool NotifyCameraUse
    {
        get => _settings.NotifyCameraUse;
        set
        {
            if (_settings.NotifyCameraUse == value) return;
            _settings.NotifyCameraUse = value;
            _settings.Save();
            OnPropertyChanged();
        }
    }

    private void TrackCameraUse(bool inUse, IReadOnlyList<string> clients)
    {
        var now = DateTime.Now;
        var present = new HashSet<string>(clients, StringComparer.OrdinalIgnoreCase);

        if (inUse && present.Count == 0)
        {
            _unknownCameraUseSince ??= now;
            if (now - _unknownCameraUseSince >= UnknownAppDelay || _openCameraUses.ContainsKey(UnknownCameraApp))
                present.Add(UnknownCameraApp);
        }
        else
        {
            _unknownCameraUseSince = null;
        }

        bool changed = false;
        foreach (string app in present)
        {
            _cameraAppSeen[app] = now;
            if (_openCameraUses.ContainsKey(app)) continue;

            if (app != UnknownCameraApp && _openCameraUses.TryGetValue(UnknownCameraApp, out var unknown)
                && now - unknown.Start < RenameWindow)
            {
                _openCameraUses.Remove(UnknownCameraApp);
                unknown.App = app;
                _openCameraUses[app] = unknown;
            }
            else
            {
                var use = new CameraUse(app == UnknownCameraApp ? null : app, now);
                _openCameraUses[app] = use;
                AddCameraUse(use);
                Notify(use.App);
            }
            changed = true;
        }

        foreach (var (app, use) in _openCameraUses.ToList())
        {
            if (present.Contains(app)) continue;
            if (_cameraAppSeen.TryGetValue(app, out var seen) && now - seen < CameraUseGrace) continue;
            use.End = seen == default ? now : seen;
            _openCameraUses.Remove(app);
            changed = true;
        }

        if (changed)
            RefreshCameraHistory();
    }

    private void Notify(string? client)
    {
        if (!_settings.NotifyCameraUse) return;
        string text = client is null ? Loc.T("VirtualCam.StartedUnknown") : Loc.T("VirtualCam.StartedBy", client);
        NotificationRequested?.Invoke("Vision Virtual Camera", text);
    }
}
