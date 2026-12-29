using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Video;
using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    private static readonly int[] AwaySecondChoices = [5, 10, 20, 30, 60];
    private const int PresentTicksToReturn = 2;

    private bool _autoAway;
    private bool _forcedCard;
    private int _awayTicks;
    private int _presentTicks;
    private int _lastFps;
    private string? _cardKey;

    private PrivacyMode CurrentCurtainMode => _autoAway || _forcedCard ? PrivacyMode.Card : (PrivacyMode)PrivacyModeIndex;

    public string BreakMessage
    {
        get => _settings.BreakMessage ?? string.Empty;
        set
        {
            string? text = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (_settings.BreakMessage == text) return;
            _settings.BreakMessage = text;
            _settings.Save();
            OnPropertyChanged();
            if (IsBreakActive)
                RenderBreakCard();
        }
    }

    public bool AutoAway
    {
        get => _settings.AutoAway;
        set
        {
            if (_settings.AutoAway == value) return;
            _settings.AutoAway = value;
            _settings.Save();
            _pipeline.Cropper.TrackPresence = value;
            _awayTicks = 0;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowBreakMessage));
            if (!value && _autoAway)
                IsPrivacyOn = false;
        }
    }

    public IReadOnlyList<string> AutoAwayOptions =>
        [.. AwaySecondChoices.Select(s => Loc.T("Break.Seconds", s))];

    public int AutoAwayIndex
    {
        get
        {
            int index = Array.IndexOf(AwaySecondChoices, _settings.AutoAwaySeconds);
            return index < 0 ? 1 : index;
        }
        set
        {
            if (value < 0 || value >= AwaySecondChoices.Length || _settings.AutoAwaySeconds == AwaySecondChoices[value]) return;
            _settings.AutoAwaySeconds = AwaySecondChoices[value];
            _settings.Save();
            OnPropertyChanged();
        }
    }

    public bool IsBreakActive => IsPrivacyOn && CurrentCurtainMode == PrivacyMode.Card;

    public string BreakStatus => !IsBreakActive ? string.Empty
        : _autoAway ? Loc.T("Break.AwayActive")
        : Loc.T("Break.Active");

    public bool IsPrivacyBadgeVisible => IsPrivacyOn && !IsBreakActive;

    [RelayCommand]
    private void EndBreak() => IsPrivacyOn = false;

    public void BeginBreak()
    {
        if (IsPrivacyOn)
            IsPrivacyOn = false;
        _forcedCard = true;
        IsPrivacyOn = true;
    }

    private void StartBreak()
    {
        _curtain.Mode = CurrentCurtainMode;
        if (_curtain.Mode == PrivacyMode.Card)
        {
            _cardKey = null;
            RenderBreakCard();
            if (_autoAway)
                Status = Loc.T("Break.AwayOn");
        }
        NotifyBreak();
    }

    private void StopBreak()
    {
        bool wasAway = _autoAway;
        _autoAway = false;
        _forcedCard = false;
        _awayTicks = 0;
        _presentTicks = 0;
        _cardKey = null;
        _curtain.SetCard(null);
        _curtain.Mode = CurrentCurtainMode;
        NotifyBreak();
        if (wasAway)
            Status = Loc.T("Break.AwayOff");
    }

    private void TickBreak() => UpdateAutoAway();

    private void UpdateAutoAway()
    {
        if (!_settings.AutoAway || !IsSourceConnected || _lastFps == 0)
        {
            _awayTicks = 0;
            return;
        }

        if (_pipeline.Cropper.PersonPresent is not { } present) return;

        if (_autoAway)
        {
            _presentTicks = present ? _presentTicks + 1 : 0;
            if (_presentTicks >= PresentTicksToReturn)
                IsPrivacyOn = false;
            return;
        }

        if (IsPrivacyOn || present)
        {
            _awayTicks = 0;
            return;
        }

        if (++_awayTicks < _settings.AutoAwaySeconds) return;
        _autoAway = true;
        IsPrivacyOn = true;
    }

    private void RenderBreakCard()
    {
        string title = _settings.BreakMessage ?? Loc.T("Break.Title");
        if (title == _cardKey) return;

        try
        {
            _curtain.SetCard(_platform.RenderCard(title, null, OutputFormat.Width, OutputFormat.Height));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or OutOfMemoryException)
        {
            AppLog.Warn("The break card could not be drawn", ex);
        }
        _cardKey = title;
    }

    private void NotifyBreak()
    {
        OnPropertyChanged(nameof(IsBreakActive));
        OnPropertyChanged(nameof(BreakStatus));
        OnPropertyChanged(nameof(IsPrivacyBadgeVisible));
    }

    private void OnBreakLanguageChanged()
    {
        OnPropertyChanged(nameof(AutoAwayOptions));
        OnPropertyChanged(nameof(AutoAwayIndex));
        OnPropertyChanged(nameof(BreakStatus));
        _cardKey = null;
        if (IsBreakActive)
            RenderBreakCard();
    }
}
