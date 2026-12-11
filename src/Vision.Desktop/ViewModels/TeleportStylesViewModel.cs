using System.Windows.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Effects.Teleport;
using Vision.Desktop.Effects.Teleport.Styles;
using Vision.Desktop.Settings;

namespace Vision.Desktop.ViewModels;

public sealed record TeleportStyleItem(string Id, string Name, string Glyph);

public sealed record TeleportColorItem(BeamColor Color, Brush Brush)
{
    public string Name => Color.Name;
}

public sealed partial class TeleportStylesViewModel(TeleportEffect teleport, AppSettings settings) : ObservableObject
{
    private readonly LightBeamTeleportStyle? _beam = teleport.Styles.OfType<LightBeamTeleportStyle>().FirstOrDefault();

    public IReadOnlyList<TeleportStyleItem> Items { get; } =
        teleport.Styles.Select(s => new TeleportStyleItem(s.Id, s.Name, s.Glyph)).ToList();

    public IReadOnlyList<TeleportColorItem> Colors { get; } =
        LightBeamTeleportStyle.Colors.Select(c => new TeleportColorItem(c, ToBrush(c))).ToList();

    public TeleportStyleItem? SelectedItem
    {
        get;
        set
        {
            if (!SetProperty(ref field, value) || value is null) return;

            teleport.Style = teleport.Styles.First(s => s.Id == value.Id);
            settings.TeleportStyle = value.Id;
            settings.Save();
            OnPropertyChanged(nameof(HasColors));
        }
    }

    public TeleportColorItem? SelectedColor
    {
        get;
        set
        {
            if (!SetProperty(ref field, value) || value is null) return;

            if (_beam is not null)
                _beam.Color = value.Color;
            settings.TeleportColor = value.Color.Id;
            settings.Save();
        }
    }

    public bool HasColors => _beam is not null && SelectedItem?.Id == _beam.Id;

    public bool IsPanelOpen
    {
        get;
        set => SetProperty(ref field, value);
    }

    public void Load()
    {
        SelectedItem = Items.FirstOrDefault(i => i.Id == settings.TeleportStyle) ?? Items[0];
        SelectedColor = Colors.FirstOrDefault(c => c.Color.Id == settings.TeleportColor) ?? Colors[0];
    }

    [RelayCommand]
    private void TogglePanel() => IsPanelOpen = !IsPanelOpen;

    private static Brush ToBrush(BeamColor color)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)color.Bgr.Val2, (byte)color.Bgr.Val1, (byte)color.Bgr.Val0));
        brush.Freeze();
        return brush;
    }
}
