using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Video;
using Vision.Protocol.Session;

namespace Vision.Desktop.Core.ViewModels;

public sealed record DiagnosticItem(string Symbol, object Brush, string Title, string Detail)
{
    public bool HasDetail => Detail.Length > 0;
}

public partial class MainViewModel
{
    private const int DiagnosticWindow = 5;
    private const double GoodPing = 80;
    private const double SlowPing = 150;
    private const double WarmPhone = 38;
    private const double HotPhone = 42;
    private const int LowBattery = 15;

    private readonly Queue<DiagnosticSample> _samples = new();
    private PhoneStatus? _lastPhoneStatus;
    private long _lastDropped;
    private object? _goodBrush, _warningBrush, _problemBrush;

    public ObservableCollection<DiagnosticItem> Diagnostics { get; } = [];

    public bool HasDiagnostics => Diagnostics.Count > 0;

    [RelayCommand]
    private void RunDiagnostics()
    {
        Diagnostics.Clear();
        foreach (var item in Diagnose())
            Diagnostics.Add(item);
        OnPropertyChanged(nameof(HasDiagnostics));
    }

    [RelayCommand]
    private void CloseDiagnostics()
    {
        Diagnostics.Clear();
        OnPropertyChanged(nameof(HasDiagnostics));
    }

    private void RecordDiagnostics(int frames, long bytes)
    {
        long dropped = _pipeline.DroppedFrames;
        int droppedNow = (int)Math.Max(0, dropped - _lastDropped);
        _lastDropped = dropped;
        _samples.Enqueue(new DiagnosticSample(frames, bytes, droppedNow, _pipeline.ProcessingMs));
        while (_samples.Count > DiagnosticWindow)
            _samples.Dequeue();
    }

    private void TickDiagnostics()
    {
        if (HasDiagnostics && IsPhonePanel)
            RunDiagnostics();
    }

    private void OnDiagnosticsLanguageChanged()
    {
        if (HasDiagnostics)
            RunDiagnostics();
    }

    private List<DiagnosticItem> Diagnose()
    {
        var items = new List<DiagnosticItem>();

        if (_virtualCamera is null)
            items.Add(Problem(Loc.T("Diag.NoVirtualCamera"), VirtualCameraStatus));
        else
            items.Add(Good(Loc.T("Diag.VirtualCameraOk"), IsVirtualCameraInUse ? _virtualCameraClient ?? Loc.T("Diag.VirtualCameraInUse") : string.Empty));

        if (!IsSourceConnected)
        {
            items.Add(Problem(Loc.T("Diag.NoSource"), Loc.T("Diag.NoSourceHint")));
            return items;
        }

        double fps = _samples.Count == 0 ? 0 : _samples.Average(s => s.Frames);
        double target = OutputFormat.FrameRate;
        double received = _samples.Sum(s => s.Frames);
        double dropped = _samples.Sum(s => s.Dropped);
        double processing = _samples.Count == 0 ? 0 : _samples.Average(s => s.ProcessingMs);

        if (_source.IsPhone)
            DiagnosePhone(items, fps, target);
        else if (fps < target * 0.5)
            items.Add(Warning(Loc.T("Diag.FpsLow", Math.Round(fps), target), Loc.T("Diag.CameraFpsHint")));
        else
            items.Add(Good(Loc.T("Diag.FpsOk", Math.Round(fps)), string.Empty));

        double budget = 1000 / Math.Max(target, 1);
        bool computerSlow = received > 0 && dropped / (received + dropped) > 0.2 || processing > budget * 1.2;
        if (computerSlow)
            items.Add(Warning(Loc.T("Diag.PcSlow", Math.Round(processing)), Loc.T("Diag.PcSlowHint")));
        else
            items.Add(Good(Loc.T("Diag.PcOk", Math.Round(processing)), string.Empty));

        if (items.TrueForAll(i => ReferenceEquals(i.Brush, GoodBrush)))
            items.Insert(0, Good(Loc.T("Diag.AllGood"), string.Empty));

        return items;
    }

    private void DiagnosePhone(List<DiagnosticItem> items, double fps, double target)
    {
        string connection = _phoneOverUsb ? Loc.T("Diag.Usb") : Loc.T("Diag.WiFi");

        if (_codec == VideoCodecs.H264)
            items.Add(Good(Loc.T("Diag.H264"), connection));
        else if (!H264Decoder.IsAvailable)
            items.Add(Warning(Loc.T("Diag.Jpeg"), Loc.T("Diag.JpegNoDecoder")));
        else if (!_receiver.PhoneCodecs.Contains(VideoCodecs.H264))
            items.Add(Warning(Loc.T("Diag.Jpeg"), Loc.T("Diag.JpegPhone")));
        else
            items.Add(Warning(Loc.T("Diag.Jpeg"), Loc.T("Diag.JpegFallback")));

        string networkHint = _phoneOverUsb ? Loc.T("Diag.UsbHint") : Loc.T("Diag.WiFiHint");
        double phoneTarget = Math.Min(target, _codec == VideoCodecs.H264 ? target : 30);
        if (fps < phoneTarget * 0.5)
            items.Add(Problem(Loc.T("Diag.FpsLow", Math.Round(fps), phoneTarget), networkHint));
        else if (fps < phoneTarget * 0.8)
            items.Add(Warning(Loc.T("Diag.FpsLow", Math.Round(fps), phoneTarget), networkHint));
        else
            items.Add(Good(Loc.T("Diag.FpsOk", Math.Round(fps)), string.Empty));

        if (_receiver.RoundTripMs is { } ping)
        {
            if (ping < GoodPing)
                items.Add(Good(Loc.T("Diag.PingOk", Math.Round(ping)), string.Empty));
            else if (ping < SlowPing)
                items.Add(Warning(Loc.T("Diag.PingHigh", Math.Round(ping)), networkHint));
            else
                items.Add(Problem(Loc.T("Diag.PingHigh", Math.Round(ping)), networkHint));
        }

        if (_lastPhoneStatus is { } status)
        {
            if (status.Temperature is { } temperature && temperature >= HotPhone)
                items.Add(Problem(Loc.T("Diag.PhoneHot", Math.Round(temperature)), Loc.T("Diag.PhoneHotHint")));
            else if (status.Temperature is { } warm && warm >= WarmPhone)
                items.Add(Warning(Loc.T("Diag.PhoneWarm", Math.Round(warm)), Loc.T("Diag.PhoneHotHint")));

            if (!status.Charging && status.Battery >= 0 && status.Battery <= LowBattery)
                items.Add(Warning(Loc.T("Diag.PhoneBattery", status.Battery), Loc.T("Diag.PhoneBatteryHint")));
        }
    }

    private object GoodBrush => _goodBrush ??= _platform.CreateColorBrush(0x2E, 0xCC, 0x71);

    private object WarningBrush => _warningBrush ??= _platform.CreateColorBrush(0xF3, 0x9C, 0x12);

    private object ProblemBrush => _problemBrush ??= _platform.CreateColorBrush(0xE7, 0x4C, 0x3C);

    private DiagnosticItem Good(string title, string detail) => new("✓", GoodBrush, title, detail);

    private DiagnosticItem Warning(string title, string detail) => new("!", WarningBrush, title, detail);

    private DiagnosticItem Problem(string title, string detail) => new("✕", ProblemBrush, title, detail);

    private readonly record struct DiagnosticSample(int Frames, long Bytes, int Dropped, double ProcessingMs);
}
