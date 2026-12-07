using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Imaging;
using Vision.Desktop.Networking;
using Vision.Protocol;

namespace Vision.Desktop.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly FrameReceiver _receiver = new(Ports.Frames);
    private readonly DiscoveryResponder _discovery = new(Ports.Frames);
    private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;
    private readonly DispatcherTimer _statsTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private int _frameCount;
    private long _byteCount;
    private int _decoding;
    private int _userRotation;
    private int _deviceRotation;

    public MainViewModel()
    {
        Status = "Uruchamianie...";
        Stats = string.Empty;

        _receiver.FrameReceived += OnFrameReceived;
        _receiver.StatusChanged += s => _dispatcher.BeginInvoke(() => Status = s);
        _statsTimer.Tick += (_, _) => UpdateStats();
    }

    [ObservableProperty]
    public partial ImageSource? Preview { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; }

    [ObservableProperty]
    public partial string Stats { get; set; }

    [ObservableProperty]
    public partial double Rotation { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MirrorScaleX))]
    public partial bool IsMirrored { get; set; }

    public double MirrorScaleX => IsMirrored ? -1 : 1;

    public void Start()
    {
        _receiver.Start();
        _discovery.Start();
        _statsTimer.Start();
    }

    [RelayCommand]
    private void Rotate()
    {
        _userRotation = (_userRotation + 90) % 360;
        Rotation = (_userRotation + _deviceRotation) % 360;
    }

    [RelayCommand]
    private void Mirror() => IsMirrored = !IsMirrored;

    private void OnFrameReceived(byte[] jpeg, int deviceRotation)
    {
        Interlocked.Increment(ref _frameCount);
        Interlocked.Add(ref _byteCount, jpeg.Length);

        if (Interlocked.Exchange(ref _decoding, 1) == 1) return;

        var image = JpegDecoder.Decode(jpeg);

        _dispatcher.BeginInvoke(() =>
        {
            _deviceRotation = deviceRotation;
            Rotation = (_userRotation + _deviceRotation) % 360;
            Preview = image;
            Interlocked.Exchange(ref _decoding, 0);
        });
    }

    private void UpdateStats()
    {
        var frames = Interlocked.Exchange(ref _frameCount, 0);
        var bytes = Interlocked.Exchange(ref _byteCount, 0);
        Stats = $"{frames} FPS · {bytes * 8 / 1_000_000.0:F1} Mb/s";
    }

    public void Dispose()
    {
        _statsTimer.Stop();
        _receiver.Dispose();
        _discovery.Dispose();
    }
}