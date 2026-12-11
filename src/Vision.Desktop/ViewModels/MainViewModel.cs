using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Networking;
using Vision.Desktop.Services;
using Vision.Desktop.Settings;
using Vision.Desktop.Video;
using Vision.Desktop.VirtualCam;
using Vision.Protocol;

namespace Vision.Desktop.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly FrameReceiver _receiver = new(Ports.Frames);
    private readonly DiscoveryResponder _discovery = new(Ports.Frames);
    private readonly FramePipeline _pipeline = new();
    private readonly Dispatcher _dispatcher = Application.Current.Dispatcher;
    private readonly DispatcherTimer _statsTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private readonly WriteableBitmap _previewBitmap = new(OutputFormat.Width, OutputFormat.Height, 96, 96, PixelFormats.Bgr24, null);
    private readonly byte[] _previewBuffer = new byte[OutputFormat.BufferSize];

    private SoftcamCamera? _virtualCamera;
    private int _previewPending;
    private int _frameCount;
    private long _byteCount;
    private readonly AppSettings _settings = AppSettings.Load();

    public BackgroundsViewModel Backgrounds { get; }

    public TeleportStylesViewModel TeleportStyles { get; }

    public MainViewModel()
    {
        Preview = _previewBitmap;
        Status = "Uruchamianie...";
        Stats = string.Empty;
        VirtualCameraStatus = string.Empty;

        Backgrounds = new BackgroundsViewModel(_pipeline, _settings, new FilePickerService());
        Backgrounds.StatusChanged += s => _dispatcher.BeginInvoke(() => Status = s);

        TeleportStyles = new TeleportStylesViewModel(_pipeline.Teleport, _settings);
        Backgrounds.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BackgroundsViewModel.IsPanelOpen) && Backgrounds.IsPanelOpen)
                TeleportStyles.IsPanelOpen = false;
            if (e.PropertyName == nameof(BackgroundsViewModel.IsActive))
                TeleportCommand.NotifyCanExecuteChanged();
        };
        TeleportStyles.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TeleportStylesViewModel.IsPanelOpen) && TeleportStyles.IsPanelOpen)
                Backgrounds.IsPanelOpen = false;
        };

        _pipeline.StageFailed += message => _dispatcher.BeginInvoke(() =>
        {
            Backgrounds.Reset();
            Status = message;
        });
        _receiver.FrameReceived += OnFrameReceived;
        _receiver.StatusChanged += s => _dispatcher.BeginInvoke(() => Status = s);
        _pipeline.FrameReady += OnFrameComposed;
        _statsTimer.Tick += (_, _) => UpdateStats();
    }

    [ObservableProperty]
    public partial ImageSource Preview { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; }

    [ObservableProperty]
    public partial string Stats { get; set; }

    [ObservableProperty]
    public partial string VirtualCameraStatus { get; set; }

    public void Start()
    {
        StartVirtualCamera();
        _receiver.Start();
        _discovery.Start();
        _statsTimer.Start();
        Backgrounds.Load();
        TeleportStyles.Load();
    }

    [RelayCommand]
    private void Rotate() => _pipeline.RotateClockwise();

    [RelayCommand]
    private void Mirror() => _pipeline.ToggleMirror();

    private void StartVirtualCamera()
    {
        try
        {
            _virtualCamera = new SoftcamCamera();
            VirtualCameraStatus = "Kamera wirtualna: aktywna";
        }
        catch (DllNotFoundException)
        {
            VirtualCameraStatus = "Kamera wirtualna: brak softcam.dll";
        }
        catch (InvalidOperationException ex)
        {
            VirtualCameraStatus = "Kamera wirtualna: " + ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(CanTeleport))]
    private void Teleport() => _pipeline.Teleport.Toggle();

    private bool CanTeleport() => Backgrounds.IsActive;

    // TODO [DO ROZWOJU] Teleportacja bez własnego tła (niewidzialność) – wyłączona; teleport działa tylko z własnym tłem.
    // [RelayCommand]
    // private async Task TeleportAsync()
    // {
    //     if (!await Backgrounds.EnsureTeleportReadyAsync()) return;
    //
    //     // TODO [DO ROZWOJU] Zapamiętywanie tła (niewidzialność bez własnego tła) – funkcja wyłączona, do dokończenia w przyszłości.
    //     // if (Backgrounds.SelectedItem is not { IsNone: false } && !Backgrounds.HasCleanPlate)
    //     //     Status = "Wskazówka: najpierw „Zapamiętaj tło” (Z) – wtedy znikniesz bez śladu";
    //
    //     _pipeline.Teleport.Toggle();
    // }
    private void OnFrameReceived(byte[] jpeg, int deviceRotation)
    {
        Interlocked.Increment(ref _frameCount);
        Interlocked.Add(ref _byteCount, jpeg.Length);
        _pipeline.Submit(jpeg, deviceRotation);
    }

    private void OnFrameComposed(byte[] frame)
    {
        _virtualCamera?.Send(frame);

        if (Interlocked.Exchange(ref _previewPending, 1) == 1) return;

        Buffer.BlockCopy(frame, 0, _previewBuffer, 0, OutputFormat.BufferSize);
        _dispatcher.BeginInvoke(() =>
        {
            _previewBitmap.WritePixels(
                new Int32Rect(0, 0, OutputFormat.Width, OutputFormat.Height),
                _previewBuffer, OutputFormat.Stride, 0);
            Interlocked.Exchange(ref _previewPending, 0);
        });
    }

    private void UpdateStats()
    {
        var frames = Interlocked.Exchange(ref _frameCount, 0);
        var bytes = Interlocked.Exchange(ref _byteCount, 0); 
        Stats = $"{frames} FPS · {bytes * 8 / 1_000_000.0:F1} Mb/s · obróbka {_pipeline.ProcessingMs:F0} ms · tło {_pipeline.MattingMs:F0} ms";
    }

    public void Dispose()
    {
        _statsTimer.Stop();
        _receiver.Dispose();
        _discovery.Dispose();
        _virtualCamera?.Dispose();
        Backgrounds.Dispose();
        _pipeline.Dispose();
    }
}