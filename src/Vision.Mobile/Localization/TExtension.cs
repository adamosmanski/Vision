using Microsoft.Maui.Controls.Xaml;

namespace Vision.Mobile.Localization;

/// <summary>Użycie w XAML: Text="{loc:T Key=Button_Connect}". Klucze bez kropek (ścieżki wiązań MAUI dzielą się po kropce).</summary>
[ContentProperty(nameof(Key))]
public sealed class TExtension : IMarkupExtension<BindingBase>
{
    public string Key { get; set; } = string.Empty;

    public BindingBase ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]", BindingMode.OneWay, source: LocSource.Instance);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}
