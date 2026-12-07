using System;
using System.Collections.Generic;
using System.Text;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Mobile.Camera;
using Vision.Mobile.Networking;

namespace Vision.Mobile.ViewModels
{
    public sealed partial class MainViewModel : ObservableObject
    {
        private readonly ICameraHost _camera;
        private readonly FrameSender _sender = new();
        private int _frames;

        public MainViewModel(ICameraHost camera)
        {
            _camera = camera;
            Status = "Niepołączony";
            SelectedResolution = Resolutions[1];
            JpegQuality = CameraSettings.JpegQuality;

            _sender.Disconnected += message => MainThread.BeginInvokeOnMainThread(() =>
            {
                IsConnected = false;
                Status = message;
            });
        }

        public IReadOnlyList<ResolutionOption> Resolutions { get; } = [new(640, 480), new(1280, 720), new(1920, 1080)];

        [ObservableProperty]
        public partial string Status { get; set; }

        [ObservableProperty]
        public partial ResolutionOption SelectedResolution { get; set; }

        [ObservableProperty]
        public partial double JpegQuality { get; set; }

        [ObservableProperty]
        public partial bool IsConnected { get; set; }

        [RelayCommand]
        private async Task ConnectAsync()
        {
            try
            {
                Status = "Szukam komputera...";
                var host = await DiscoveryClient.FindAsync();
                if (host is null)
                {
                    Status = "Nie znaleziono komputera. Sprawdź, czy Vision działa na PC i czy jesteście w tej samej sieci.";
                    return;
                }

                Status = $"Łączę z {host.Name}...";
                await _sender.ConnectAsync(host.Address, host.Port);
                IsConnected = true;
                Status = $"Połączono z {host.Name}";

                if (!await _camera.StartCameraAsync())
                    Status = "Brak zgody na kamerę";
            }
            catch (Exception ex)
            {
                IsConnected = false;
                Status = "Nie udało się połączyć: " + ex.Message;
            }
        }

        [RelayCommand]
        private void SwitchCamera() => _camera.SwitchCamera();

        partial void OnSelectedResolutionChanged(ResolutionOption value)
        {
            CameraSettings.Resolution = value;
            _camera.ApplyCameraSettings();
        }

        partial void OnJpegQualityChanged(double value) => CameraSettings.JpegQuality = (int)value;

        public void OnFrame(byte[] jpeg, int rotation)
        {
            _sender.Send(jpeg, rotation);

            if (++_frames % 30 == 0 && _sender.IsConnected)
            {
                var text = $"Wysłano {_frames} klatek · JPEG {CameraStats.JpegMs:F0} ms · " +
                           $"pominięte {_sender.Dropped} · {jpeg.Length / 1024} KB";
                MainThread.BeginInvokeOnMainThread(() => Status = text);
            }
        }
    }
}
