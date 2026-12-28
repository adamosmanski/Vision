using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Localization;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    public const int SetupSteps = 3;

    private int _setupStep;
    private bool _isSetupVisible;

    public bool IsSetupVisible
    {
        get => _isSetupVisible;
        private set
        {
            if (SetProperty(ref _isSetupVisible, value))
                OnPropertyChanged(nameof(SetupAnnouncement));
        }
    }

    public int SetupStep
    {
        get => _setupStep;
        private set
        {
            if (!SetProperty(ref _setupStep, value)) return;
            OnPropertyChanged(nameof(IsSetupLanguageStep));
            OnPropertyChanged(nameof(IsSetupSourceStep));
            OnPropertyChanged(nameof(IsSetupTestStep));
            OnPropertyChanged(nameof(IsSetupFirstStep));
            OnPropertyChanged(nameof(IsSetupLastStep));
            OnPropertyChanged(nameof(IsSetupBackVisible));
            OnSetupTextChanged();
        }
    }

    public bool IsSetupLanguageStep => SetupStep == 0;

    public bool IsSetupSourceStep => SetupStep == 1;

    public bool IsSetupTestStep => SetupStep == 2;

    public bool IsSetupFirstStep => SetupStep == 0;

    public bool IsSetupLastStep => SetupStep == SetupSteps - 1;

    public bool IsSetupBackVisible => SetupStep > 0;

    public string SetupProgress => Loc.T("Setup.Progress", SetupStep + 1, SetupSteps);

    public string SetupTitle => SetupStep switch
    {
        0 => Loc.T("Setup.LanguageTitle"),
        1 => Loc.T("Setup.SourceTitle"),
        _ => Loc.T("Setup.TestTitle"),
    };

    public string SetupText => SetupStep switch
    {
        0 => Loc.T("Setup.LanguageText"),
        1 => Loc.T("Setup.SourceText"),
        _ => IsSourceConnected ? Loc.T("Setup.TestOk") + " " + Loc.T("Help.VirtualCamPick") : Loc.T("Setup.TestWaiting"),
    };

    public string SetupNextText => IsSetupLastStep ? Loc.T("Setup.Finish") : Loc.T("Setup.Next");

    public string SetupAnnouncement => IsSetupVisible ? $"{SetupProgress}. {SetupTitle}. {SetupText}" : string.Empty;

    private void ShowSetupOnFirstRun()
    {
        if (_settings.SetupDone) return;
        if (_settings.LastRunVersion is not null)
        {
            _settings.SetupDone = true;
            _settings.Save();
            return;
        }
        OpenSetup();
    }

    [RelayCommand]
    private void OpenSetup()
    {
        SetupStep = 0;
        ActivePanel = null;
        IsSetupVisible = true;
        OnSetupTextChanged();
    }

    [RelayCommand]
    private void NextSetupStep()
    {
        if (IsSetupLastStep)
        {
            FinishSetup();
            return;
        }
        SetupStep++;
        ActivePanel = SetupStep == 1 ? "Phone" : null;
    }

    [RelayCommand]
    private void PreviousSetupStep()
    {
        if (IsSetupFirstStep) return;
        SetupStep--;
        ActivePanel = SetupStep == 1 ? "Phone" : null;
    }

    [RelayCommand]
    private void FinishSetup()
    {
        IsSetupVisible = false;
        if (SetupStep == 1) ActivePanel = null;
        _settings.SetupDone = true;
        _settings.Save();
    }

    public bool HandleEscape()
    {
        if (IsSetupVisible)
        {
            FinishSetup();
            return true;
        }
        if (IsSettingsPanel && SettingsPage is not null)
        {
            SettingsPage = null;
            return true;
        }
        if (ActivePanel is not null)
        {
            ActivePanel = null;
            return true;
        }
        return false;
    }

    private void OnSetupTextChanged()
    {
        OnPropertyChanged(nameof(SetupProgress));
        OnPropertyChanged(nameof(SetupTitle));
        OnPropertyChanged(nameof(SetupText));
        OnPropertyChanged(nameof(SetupNextText));
        OnPropertyChanged(nameof(SetupAnnouncement));
    }
}
