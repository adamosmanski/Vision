using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Settings;
using Vision.Desktop.Sources;

namespace Vision.Desktop.ViewModels;

public sealed partial class SourcesViewModel(AppSettings settings) : ObservableObject
{
    private VideoSourceItem? _selected;
    private bool _refreshing;

    public ObservableCollection<VideoSourceItem> Items { get; } = [VideoSourceItem.Phone];

    public event Action<VideoSourceItem>? SourceChanged;
    public event Action<string>? StatusChanged;

    public VideoSourceItem? SelectedItem
    {
        get => _selected;
        set
        {
            if (_refreshing || value is null || Equals(value, _selected)) return;

            _selected = value;
            OnPropertyChanged();
            settings.LastSource = value.Id;
            settings.Save();
            SourceChanged?.Invoke(value);
        }
    }

    public async Task LoadAsync()
    {
        await RefreshAsync();
        SelectedItem = Items.FirstOrDefault(i => i.Id == settings.LastSource) ?? VideoSourceItem.Phone;
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IReadOnlyList<CameraInfo> cameras;
        try
        {
            cameras = await LocalCamera.FindAllAsync();
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke("Nie udało się wyszukać kamer: " + ex.Message);
            return;
        }

        var selectedId = _selected?.Id;
        _refreshing = true;
        try
        {
            Items.Clear();
            Items.Add(VideoSourceItem.Phone);
            foreach (var camera in cameras)
                Items.Add(new VideoSourceItem(camera.Id, camera.Name, false));
        }
        finally
        {
            _refreshing = false;
        }

        if (selectedId is not null)
        {
            var match = Items.FirstOrDefault(i => i.Id == selectedId);
            if (match is not null)
            {
                _selected = match;
                OnPropertyChanged(nameof(SelectedItem));
            }
            else
            {
                SelectedItem = VideoSourceItem.Phone;
            }
        }

        StatusChanged?.Invoke(cameras.Count switch
        {
            0 => "Nie znaleziono kamer w komputerze",
            1 => "Znaleziono 1 kamerę",
            _ => $"Znaleziono kamery: {cameras.Count}",
        });
    }
}
