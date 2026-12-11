using System.ComponentModel;

using Vision.Mobile.Camera;
using Vision.Mobile.Services;
using Vision.Mobile.ViewModels;

namespace Vision.Mobile.Views;

public partial class MainPage : ContentPage, ICameraHost
{
    private readonly MainViewModel _viewModel;
    private CameraPreview? _camera;
    private bool _useFrontCamera;
    private bool? _landscape;
    private int _sheetVersion;
    private bool _pastCloseThreshold;

    public MainPage()
    {
        InitializeComponent();
        BindingContext = _viewModel = new MainViewModel(this);
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public async Task<bool> StartCameraAsync()
    {
        if (_camera is not null) return true;

        var status = await Permissions.RequestAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted) return false;

        DeviceDisplay.Current.KeepScreenOn = true;

        _camera = new CameraPreview(_useFrontCamera);
        _camera.FrameReady += _viewModel.OnFrame;
        PreviewHost.Children.Clear();
        PreviewHost.Children.Add(_camera);
        return true;
    }

    // Usuwa podgląd i zwalnia aparat; na ekranie wraca informacja sprzed połączenia.
    public void StopCamera()
    {
        if (_camera is null) return;

        var camera = _camera;
        _camera = null;
        _useFrontCamera = camera.UseFrontCamera;
        camera.FrameReady -= _viewModel.OnFrame;
        PreviewHost.Children.Remove(camera);
        camera.Handler?.DisconnectHandler();
        DeviceDisplay.Current.KeepScreenOn = false;
    }

    public void SwitchCamera() => _camera?.SwitchCamera();

    public void ApplyCameraSettings() => _camera?.ApplySettings();

    protected override bool OnBackButtonPressed()
    {
        if (!_viewModel.IsSettingsOpen) return base.OnBackButtonPressed();

        _viewModel.CloseSettingsCommand.Execute(null);
        return true;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsSettingsOpen)) return;

        if (_viewModel.IsSettingsOpen)
            _ = ShowSettingsAsync();
        else
            _ = HideSettingsAsync();
    }

    private async Task ShowSettingsAsync()
    {
        ++_sheetVersion;
        SettingsOverlay.IsVisible = true;
        SettingsDim.Opacity = 0;
        SettingsSheet.TranslationY = Height;

        await Task.WhenAll(
            SettingsDim.FadeToAsync(1, 180),
            SettingsSheet.TranslateToAsync(0, 0, 260, Easing.CubicOut));
    }

    private async Task HideSettingsAsync()
    {
        var version = ++_sheetVersion;

        await Task.WhenAll(
            SettingsDim.FadeToAsync(0, 160),
            SettingsSheet.TranslateToAsync(0, SettingsSheet.Height + SettingsSheet.Margin.Top, 200, Easing.CubicIn));

        if (version == _sheetVersion)
            SettingsOverlay.IsVisible = false;
    }

    private double CloseThreshold => Math.Min(140, SettingsSheet.Height * 0.25);

    // Stuknięcie poza arkuszem (w przyciemnione tło) zamyka ustawienia.
    private void OnSettingsOverlayTapped(object? sender, TappedEventArgs e)
    {
        if (e.GetPosition(SettingsOverlay) is { } point && !SettingsSheet.Frame.Contains(point))
            _viewModel.CloseSettingsCommand.Execute(null);
    }

    // Przeciągnięcie w dół zamyka ustawienia; krótkie przeciągnięcie wraca arkusz na miejsce.
    private void OnSettingsPan(object? sender, PanUpdatedEventArgs e)
    {
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                SettingsSheet.CancelAnimations();
                SettingsDim.CancelAnimations();
                _pastCloseThreshold = false;
                Haptics.Play(HapticKind.Click);
                break;

            case GestureStatus.Running:
                var offset = Math.Max(0, e.TotalY);
                SettingsSheet.TranslationY = offset;
                SettingsDim.Opacity = 1 - Math.Min(1, offset / Math.Max(1, SettingsSheet.Height));

                bool past = offset > CloseThreshold;
                if (past != _pastCloseThreshold)
                {
                    _pastCloseThreshold = past;
                    Haptics.Play(HapticKind.Tick);
                }
                break;

            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                if (SettingsSheet.TranslationY > CloseThreshold)
                {
                    _viewModel.CloseSettingsCommand.Execute(null);
                }
                else
                {
                    _ = SettingsSheet.TranslateToAsync(0, 0, 180, Easing.CubicOut);
                    _ = SettingsDim.FadeToAsync(1, 180);
                }
                break;
        }
    }

    // W poziomie ustawienia wysuwają się z boku zamiast zasłaniać cały podgląd.
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0 || height <= 0) return;

        bool landscape = width > height;
        if (landscape == _landscape) return;
        _landscape = landscape;

        if (landscape)
        {
            SettingsSheet.HorizontalOptions = LayoutOptions.End;
            SettingsSheet.WidthRequest = 420;
            SettingsSheet.Margin = new Thickness(0, 12, 12, 0);
        }
        else
        {
            SettingsSheet.HorizontalOptions = LayoutOptions.Fill;
            SettingsSheet.WidthRequest = -1;
            SettingsSheet.Margin = new Thickness(0, 48, 0, 0);
        }
    }
}
