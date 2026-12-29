using System.Collections.ObjectModel;

using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    private const int CameraHistoryLimit = 10;

    private readonly List<CameraUse> _cameraUses = [];

    public ObservableCollection<string> CameraHistory { get; } = [];

    public bool HasCameraHistory => CameraHistory.Count > 0;

    public bool IsCameraHistoryEmpty => CameraHistory.Count == 0;

    partial void BeginCameraUse(string? client)
    {
        _cameraUses.Insert(0, new CameraUse(client, DateTime.Now));
        if (_cameraUses.Count > CameraHistoryLimit)
            _cameraUses.RemoveAt(_cameraUses.Count - 1);
        RefreshCameraHistory();
    }

    partial void NameCameraUse(string client)
    {
        if (_cameraUses.Count > 0 && _cameraUses[0].End is null)
            _cameraUses[0].App = client;
        RefreshCameraHistory();
    }

    partial void FinishCameraUse()
    {
        if (_cameraUses.Count > 0 && _cameraUses[0].End is null)
            _cameraUses[0].End = DateTime.Now;
        RefreshCameraHistory();
    }

    private void RefreshCameraHistory()
    {
        CameraHistory.Clear();
        foreach (var use in _cameraUses)
        {
            string app = use.App ?? Loc.T("Privacy.UnknownApp");
            string start = FormatUseTime(use.Start);
            CameraHistory.Add(use.End is { } end
                ? Loc.T("Privacy.HistoryRange", app, start, FormatUseTime(end))
                : Loc.T("Privacy.HistoryNow", app, start));
        }
        OnPropertyChanged(nameof(HasCameraHistory));
        OnPropertyChanged(nameof(IsCameraHistoryEmpty));
    }

    private static string FormatUseTime(DateTime time) =>
        time.Date == DateTime.Today ? time.ToString("t", Loc.Culture) : time.ToString("g", Loc.Culture);

    private sealed class CameraUse(string? app, DateTime start)
    {
        public string? App { get; set; } = app;

        public DateTime Start { get; } = start;

        public DateTime? End { get; set; }
    }
}
