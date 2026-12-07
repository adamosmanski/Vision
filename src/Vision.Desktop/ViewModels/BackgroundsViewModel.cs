using System.Collections.ObjectModel;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Backgrounds;
using Vision.Desktop.Segmentation;
using Vision.Desktop.Services;
using Vision.Desktop.Settings;
using Vision.Desktop.Video;

namespace Vision.Desktop.ViewModels;

public sealed partial class BackgroundsViewModel(
    FramePipeline pipeline, AppSettings settings, IFilePickerService filePicker) : ObservableObject, IDisposable
{
    private readonly SemaphoreSlim _applyLock = new(1, 1);
    private BackgroundCompositor? _compositor;
    private bool _suppressApply;

    public event Action<string>? StatusChanged;

    public ObservableCollection<BackgroundItem> Items { get; } = [];

    public BackgroundItem? SelectedItem
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && !_suppressApply)
                _ = ApplyAsync(value ?? BackgroundItem.None);
        }
    }

    [ObservableProperty]
    public partial bool IsPanelOpen { get; set; } = false;

    public bool IsActive => _compositor is not null && SelectedItem is { IsNone: false };

    public void Load()
    {
        foreach (var item in BackgroundLibrary.Load())
            Items.Add(item);

        var last = Items.FirstOrDefault(i =>
            string.Equals(i.FilePath, settings.LastBackground, StringComparison.OrdinalIgnoreCase));

        if (last is { IsNone: false })
            SelectedItem = last;
        else
            SelectWithoutApplying(BackgroundItem.None);
    }

    public void Reset() => SelectWithoutApplying(BackgroundItem.None);

    [RelayCommand]
    private void TogglePanel() => IsPanelOpen = !IsPanelOpen;

    [RelayCommand]
    private void Add()
    {
        var path = filePicker.PickFile("Wybierz tło", BackgroundLibrary.DialogFilter);
        if (path is null) return;

        try
        {
            var item = BackgroundLibrary.Import(path);
            Items.Add(item);
            SelectedItem = item;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            StatusChanged?.Invoke("Nie udało się dodać tła: " + ex.Message);
        }
    }

    private async Task ApplyAsync(BackgroundItem item)
    {
        await _applyLock.WaitAsync();
        try
        {
            if (item.IsNone)
            {
                pipeline.SetBackgroundCompositor(null);
                _compositor?.ReplaceBackground(null)?.Dispose();
                Save(null);
                StatusChanged?.Invoke("Tło wyłączone");
                return;
            }

            if (_compositor is null)
            {
                StatusChanged?.Invoke("Ładuję model usuwania tła...");
                var matter = await Task.Run(() => new BackgroundMatter(AppPaths.MattingModel));
                _compositor = new BackgroundCompositor(matter);
            }

            IBackgroundSource source = await Task.Run<IBackgroundSource>(() => item.IsVideo
                ? new VideoBackground(item.FilePath!)
                : new StaticBackground(item.FilePath!));

            _compositor.ReplaceBackground(source)?.Dispose();
            pipeline.SetBackgroundCompositor(_compositor);

            Save(item.FilePath);
            StatusChanged?.Invoke($"Tło: {item.Name} ({_compositor.Provider})");
        }
        catch (Exception ex)
        {
            pipeline.SetBackgroundCompositor(null);
            SelectWithoutApplying(BackgroundItem.None);
            StatusChanged?.Invoke("Nie udało się ustawić tła: " + ex.Message);
        }
        finally
        {
            OnPropertyChanged(nameof(IsActive));
            _applyLock.Release();
        }
    }

    private void SelectWithoutApplying(BackgroundItem item)
    {
        _suppressApply = true;
        SelectedItem = item;
        _suppressApply = false;
    }

    private void Save(string? path)
    {
        settings.LastBackground = path;
        settings.Save();
    }

    public void Dispose()
    {
        pipeline.SetBackgroundCompositor(null);
        _compositor?.Dispose();
        _applyLock.Dispose();
    }
}