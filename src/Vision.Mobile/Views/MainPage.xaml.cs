using Vision.Mobile.Camera;
using Vision.Mobile.ViewModels;

namespace Vision.Mobile.Views;

public partial class MainPage : ContentPage, ICameraHost
{
    private readonly MainViewModel _viewModel;
    private CameraPreview? _camera;

    public MainPage()
    {
        InitializeComponent();
        BindingContext = _viewModel = new MainViewModel(this);
    }

    public async Task<bool> StartCameraAsync()
    {
        if (_camera is not null) return true;

        var status = await Permissions.RequestAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted) return false;

        DeviceDisplay.Current.KeepScreenOn = true;

        _camera = new CameraPreview();
        _camera.FrameReady += _viewModel.OnFrame;
        PreviewHost.Children.Clear();
        PreviewHost.Children.Add(_camera);
        return true;
    }

    public void SwitchCamera() => _camera?.SwitchCamera();

    public void ApplyCameraSettings() => _camera?.ApplySettings();
}