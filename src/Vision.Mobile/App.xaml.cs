using Vision.Mobile.Localization;
using Vision.Mobile.ViewModels;

namespace Vision.Mobile;

public partial class App : Application
{
	public App()
	{
		var language = Preferences.Default.Get(MainViewModel.LanguageKey, string.Empty);
		Loc.Initialize(string.IsNullOrEmpty(language) ? null : language);
		InitializeComponent();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppShell());
	}
}
