using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    private bool _cameraUseOpen;
    private string? _cameraUseApp;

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

    private void TrackCameraUse(bool inUse, string? client)
    {
        if (_cameraUseOpen && (!inUse || client is not null && _cameraUseApp is not null && client != _cameraUseApp))
            EndCameraUse();

        if (!inUse) return;

        if (!_cameraUseOpen)
        {
            _cameraUseOpen = true;
            _cameraUseApp = client;
            BeginCameraUse(client);
            Notify(client);
        }
        else if (_cameraUseApp is null && client is not null)
        {
            _cameraUseApp = client;
            NameCameraUse(client);
        }
    }

    private void EndCameraUse()
    {
        _cameraUseOpen = false;
        _cameraUseApp = null;
        FinishCameraUse();
    }

    private void Notify(string? client)
    {
        if (!_settings.NotifyCameraUse) return;
        string text = client is null ? Loc.T("VirtualCam.StartedUnknown") : Loc.T("VirtualCam.StartedBy", client);
        NotificationRequested?.Invoke("Vision Virtual Camera", text);
    }

    partial void BeginCameraUse(string? client);

    partial void NameCameraUse(string client);

    partial void FinishCameraUse();
}
