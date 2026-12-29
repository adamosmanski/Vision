using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Segmentation;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Settings;
using Vision.Desktop.Core.Video;
using Vision.Desktop.Core.Localization;
using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.ViewModels;

public sealed class KeyColorItem(KeyColor color, object brush) : LocalizedText(() => color.Name)
{
    public KeyColor Color => color;
    public object Brush => brush;
}

public sealed partial class BackgroundsViewModel(
    FramePipeline pipeline,
    AppSettings settings,
    IFilePickerService filePicker,
    Func<byte, byte, byte, object> createBrush) : ObservableObject, IDisposable
{
    private const string BlurKey = "blur";
    private const string ColorKey = "color";
    private static readonly TimeSpan PreloadDelay = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _applyLock = new(1, 1);
    private BackgroundCompositor? _compositor;
    private bool _suppressApply;
    private int _request;

    public event Action<string>? StatusChanged;

    public ObservableCollection<BackgroundItem> Items { get; } = [];

    public BackgroundItem? SelectedItem
    {
        get;
        set
        {
            if (!SetProperty(ref field, value)) return;

            OnPropertyChanged(nameof(IsBlurSelected));
            OnPropertyChanged(nameof(IsColorSelected));
            OnPropertyChanged(nameof(IsMaskSelected));
            if (!_suppressApply)
                _ = ApplyAsync(value ?? BackgroundItem.None, Interlocked.Increment(ref _request));
        }
    }

    public bool IsActive => _compositor is not null && SelectedItem is { IsImage: true } or { IsColor: true };

    public bool IsPreparing
    {
        get;
        private set => SetProperty(ref field, value);
    }

    public bool IsBlurSelected => SelectedItem is { IsBlur: true };

    public bool IsColorSelected => SelectedItem is { IsColor: true };

    public bool IsMaskSelected => SelectedItem is { IsNone: false };

    public IReadOnlyList<KeyColorItem> KeyColors { get; } =
        KeyColor.All.Select(c => new KeyColorItem(c, createBrush(c.Red, c.Green, c.Blue))).ToList();

    public KeyColorItem? SelectedKeyColor
    {
        get => KeyColors.FirstOrDefault(c => c.Color.Id == KeyColor.Find(settings.KeyColor).Id);
        set
        {
            if (value is null || settings.KeyColor == value.Color.Id) return;
            settings.KeyColor = value.Color.Id;
            settings.Save();
            if (_compositor is not null && IsColorSelected)
                DisposeLater(_compositor.ReplaceBackground(new SolidColorBackground(value.Color)));
            OnPropertyChanged();
        }
    }

    public int MaskFill
    {
        get => settings.MaskFill;
        set
        {
            value = Math.Clamp(value, 0, 100);
            if (settings.MaskFill == value) return;
            settings.MaskFill = value;
            settings.SaveSoon();
            if (_compositor is not null)
                _compositor.MaskFill = value;
            OnPropertyChanged();
        }
    }

    public int EdgeSmoothing
    {
        get => settings.EdgeSmoothing;
        set
        {
            value = Math.Clamp(value, 0, 100);
            if (settings.EdgeSmoothing == value) return;
            settings.EdgeSmoothing = value;
            settings.SaveSoon();
            if (_compositor is not null)
                _compositor.EdgeSmoothing = value;
            OnPropertyChanged();
        }
    }

    public bool PortraitBlur
    {
        get => settings.PortraitBlur;
        set
        {
            if (settings.PortraitBlur == value) return;
            settings.PortraitBlur = value;
            settings.Save();
            if (_compositor is not null)
                _compositor.PortraitBlur = value;
            OnPropertyChanged();
        }
    }

    public int BlurStrength
    {
        get => settings.BlurStrength;
        set
        {
            value = Math.Clamp(value, 1, 100);
            if (settings.BlurStrength == value) return;
            settings.BlurStrength = value;
            settings.SaveSoon();
            if (_compositor is not null && IsBlurSelected)
                _compositor.BlurStrength = value;
            OnPropertyChanged();
        }
    }

    public void Load()
    {
        foreach (var item in BackgroundLibrary.Load())
            Items.Add(item);

        var last = settings.LastBackground == BlurKey ? BackgroundItem.Blur
            : settings.LastBackground == ColorKey ? BackgroundItem.Color
            : Items.FirstOrDefault(i => i.IsImage &&
                string.Equals(i.FilePath, settings.LastBackground, StringComparison.OrdinalIgnoreCase));

        if (last is { IsNone: false })
            SelectedItem = last;
        else
        {
            SelectWithoutApplying(BackgroundItem.None);
            if (settings.UsedBackgrounds)
                _ = PreloadAsync();
        }
    }

    private async Task PreloadAsync()
    {
        await Task.Delay(PreloadDelay);
        await _applyLock.WaitAsync();
        try
        {
            if (_compositor is null)
                _compositor = await CreateCompositorAsync();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Background model preload failed", ex);
        }
        finally
        {
            _applyLock.Release();
        }
    }

    public void ApplyFromSettings()
    {
        OnPropertyChanged(nameof(SelectedKeyColor));
        OnPropertyChanged(nameof(MaskFill));
        OnPropertyChanged(nameof(EdgeSmoothing));
        OnPropertyChanged(nameof(BlurStrength));
        OnPropertyChanged(nameof(PortraitBlur));
        if (_compositor is not null)
        {
            _compositor.PortraitBlur = settings.PortraitBlur;
            _compositor.MaskFill = settings.MaskFill;
            _compositor.EdgeSmoothing = settings.EdgeSmoothing;
        }

        var target = settings.LastBackground == BlurKey ? BackgroundItem.Blur
            : settings.LastBackground == ColorKey ? BackgroundItem.Color
            : Items.FirstOrDefault(i => i.IsImage &&
                string.Equals(i.FilePath, settings.LastBackground, StringComparison.OrdinalIgnoreCase))
            ?? BackgroundItem.None;

        if (!ReferenceEquals(target, SelectedItem))
            SelectedItem = target;
        else if (!target.IsNone)
            _ = ApplyAsync(target, Interlocked.Increment(ref _request));
    }

    public void Reset()
    {
        SelectWithoutApplying(BackgroundItem.None);
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IsColorSelected));
        OnPropertyChanged(nameof(IsMaskSelected));
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var path = await filePicker.PickFileAsync(Loc.T("Backgrounds.PickTitle"), BackgroundLibrary.DialogFilter);
        if (path is null) return;

        try
        {
            var item = BackgroundLibrary.Import(path);
            Items.Add(item);
            SelectedItem = item;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            StatusChanged?.Invoke(Loc.T("Backgrounds.AddFailed", ex.Message));
        }
    }

    private async Task ApplyAsync(BackgroundItem item, int request)
    {
        await _applyLock.WaitAsync();
        if (request != Volatile.Read(ref _request))
        {
            _applyLock.Release();
            return;
        }

        bool needsPreparing = !item.IsNone && (_compositor is null || !item.IsBlur && !item.IsColor);
        if (needsPreparing)
            IsPreparing = true;
        try
        {
            if (item.IsNone)
            {
                pipeline.SetBackgroundCompositor(null);
                DisposeLater(_compositor?.ReplaceBackground(null));
                Save(null);
                StatusChanged?.Invoke(Loc.T("Backgrounds.Off"));
                return;
            }

            await EnsureCompositorAsync();

            if (item.IsBlur)
            {
                _compositor!.ProduceAlpha = false;
                DisposeLater(_compositor.ReplaceBackground(null));
                _compositor.BlurStrength = settings.BlurStrength;
                pipeline.Teleport.Reset();
                pipeline.SetBackgroundCompositor(_compositor);
                Save(BlurKey);
                StatusChanged?.Invoke(Loc.T("Backgrounds.BlurActive", _compositor.Provider));
                return;
            }

            if (item.IsColor)
            {
                var color = KeyColor.Find(settings.KeyColor);
                _compositor!.BlurStrength = 0;
                _compositor.ProduceAlpha = true;
                DisposeLater(_compositor.ReplaceBackground(new SolidColorBackground(color)));
                pipeline.SetBackgroundCompositor(_compositor);
                Save(ColorKey);
                StatusChanged?.Invoke(Loc.T("Backgrounds.ColorActive", color.Name, _compositor.Provider));
                return;
            }

            var started = Stopwatch.GetTimestamp();
            IBackgroundSource source = await Task.Run<IBackgroundSource>(() => item.IsVideo
                ? new VideoBackground(item.FilePath!)
                : new StaticBackground(item.FilePath!));
            AppLog.Info($"Background image loaded in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms");

            if (request != Volatile.Read(ref _request))
            {
                source.Dispose();
                return;
            }

            _compositor!.BlurStrength = 0;
            _compositor.ProduceAlpha = false;
            var previous = _compositor.ReplaceBackground(source);
            pipeline.SetBackgroundCompositor(_compositor);
            DisposeLater(previous);

            Save(item.FilePath);
            StatusChanged?.Invoke(Loc.T("Backgrounds.Active", item.Name, _compositor!.Provider));
        }
        catch (Exception ex)
        {
            pipeline.SetBackgroundCompositor(null);
            SelectWithoutApplying(BackgroundItem.None);
            StatusChanged?.Invoke(Loc.T("Backgrounds.SetFailed", ex.Message));
        }
        finally
        {
            if (needsPreparing)
                IsPreparing = false;
            OnPropertyChanged(nameof(IsActive));
            _applyLock.Release();
        }
    }

    public async Task ReloadModelAsync()
    {
        await _applyLock.WaitAsync();
        try
        {
            pipeline.SetBackgroundCompositor(null);
            if (_compositor is { } old)
            {
                _compositor = null;
                await Task.Run(() =>
                {
                    pipeline.WaitForCurrentFrame();
                    old.Dispose();
                });
            }
        }
        finally
        {
            _applyLock.Release();
        }

        OnPropertyChanged(nameof(IsActive));
        if (SelectedItem is { IsNone: false } item)
            await ApplyAsync(item, Interlocked.Increment(ref _request));
    }

    private static void DisposeLater(IBackgroundSource? source)
    {
        if (source is not null)
            _ = Task.Run(source.Dispose);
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
        pipeline.WaitForCurrentFrame();
        _compositor?.Dispose();
        _applyLock.Dispose();
    }

    private async Task EnsureCompositorAsync()
    {
        if (_compositor is not null) return;

        StatusChanged?.Invoke(Loc.T("Backgrounds.LoadingModel"));
        _compositor = await CreateCompositorAsync();
        StatusChanged?.Invoke(Loc.T("Backgrounds.ModelReady", _compositor.Provider));
    }

    private async Task<BackgroundCompositor> CreateCompositorAsync()
    {
        var matter = await Task.Run(() =>
        {
            var started = Stopwatch.GetTimestamp();
            var created = new BackgroundMatter(AppPaths.MattingModel, settings.UseGpu);
            var loaded = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            try
            {
                created.WarmUp();
            }
            catch
            {
                created.Dispose();
                throw;
            }
            var warmed = Stopwatch.GetElapsedTime(started).TotalMilliseconds - loaded;
            AppLog.Info($"Background model ({created.Provider}) loaded in {loaded:0} ms, first frames in {warmed:0} ms");
            return created;
        });

        if (!settings.UsedBackgrounds)
        {
            settings.UsedBackgrounds = true;
            settings.Save();
        }

        return new BackgroundCompositor(matter)
        {
            EdgeSmoothing = settings.EdgeSmoothing,
            MaskFill = settings.MaskFill,
            PortraitBlur = settings.PortraitBlur,
        };
    }
}