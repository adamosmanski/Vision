using System.Text.Json;

using CommunityToolkit.Mvvm.Input;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Localization;
using Vision.Desktop.Core.Services;
using Vision.Desktop.Core.Video;
using Vision.Protocol.Diagnostics;

namespace Vision.Desktop.Core.ViewModels;

public partial class MainViewModel
{
    private LocalApiServer? _api;

    public bool ApiEnabled
    {
        get => _settings.ApiEnabled;
        set
        {
            if (_settings.ApiEnabled == value) return;
            _settings.ApiEnabled = value;
            if (value && string.IsNullOrEmpty(_settings.ApiToken))
                _settings.ApiToken = LocalApiServer.NewToken();
            _settings.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(ApiToken));
            OnPropertyChanged(nameof(ApiExample));
            if (value) StartApi(); else StopApi();
        }
    }

    public string ApiAddress => $"http://127.0.0.1:{_settings.ApiPort}";

    public string ApiToken => _settings.ApiToken ?? string.Empty;

    public string ApiExample => $"{ApiAddress}/api/teleport?token={ApiToken}";

    [RelayCommand]
    private void NewApiToken()
    {
        _settings.ApiToken = LocalApiServer.NewToken();
        _settings.Save();
        OnPropertyChanged(nameof(ApiToken));
        OnPropertyChanged(nameof(ApiExample));
    }

    private void StartApi()
    {
        if (_api is not null || !_settings.ApiEnabled) return;
        try
        {
            _api = new LocalApiServer(_settings.ApiPort, () => _settings.ApiToken ?? string.Empty, HandleApiAsync);
            _api.Start();
        }
        catch (System.Net.Sockets.SocketException ex)
        {
            _api?.Dispose();
            _api = null;
            AppLog.Warn("Local API could not start", ex);
            Status = Loc.T("Api.Failed", _settings.ApiPort, ex.Message);
        }
    }

    private void StopApi()
    {
        _api?.Dispose();
        _api = null;
    }

    private Task<ApiResult> HandleApiAsync(string path, IReadOnlyDictionary<string, string> query)
    {
        var done = new TaskCompletionSource<ApiResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _platform.Post(() =>
        {
            try
            {
                done.SetResult(HandleApi(path, query));
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        });
        return done.Task;
    }

    private ApiResult HandleApi(string path, IReadOnlyDictionary<string, string> query)
    {
        switch (path)
        {
            case "/api" or "/api/status":
                return ApiStatus(200);

            case "/api/teleport":
                if (!TeleportCommand.CanExecute(null))
                    return ApiFailure(409, "a custom background must be on");
                TeleportCommand.Execute(null);
                return ApiStatus(200);

            case "/api/effect":
            {
                string id = query.GetValueOrDefault("id") ?? string.Empty;
                if (id.Equals("random", StringComparison.OrdinalIgnoreCase))
                {
                    TeleportStyles.RandomMode = true;
                    return ApiStatus(200);
                }
                if (TeleportStyles.Items.FirstOrDefault(i => i.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) is not { } item)
                    return ApiFailure(404, "unknown effect");
                TeleportStyles.RandomMode = false;
                TeleportStyles.SelectedItem = item;
                return ApiStatus(200);
            }

            case "/api/background":
            {
                string id = query.GetValueOrDefault("id") ?? string.Empty;
                var items = Backgrounds.Items;
                int current = Backgrounds.SelectedItem is { } selected ? items.IndexOf(selected) : -1;
                BackgroundItem? target = id.ToLowerInvariant() switch
                {
                    "none" => items.FirstOrDefault(i => i.IsNone),
                    "blur" => items.FirstOrDefault(i => i.IsBlur),
                    "color" => items.FirstOrDefault(i => i.IsColor),
                    "next" => items.Count == 0 ? null : items[(current + 1 + items.Count) % items.Count],
                    "previous" => items.Count == 0 ? null : items[(current - 1 + items.Count) % items.Count],
                    _ when int.TryParse(id, out int index) && index >= 0 && index < items.Count => items[index],
                    _ => items.FirstOrDefault(i => i.Name.Equals(id, StringComparison.OrdinalIgnoreCase)),
                };
                if (target is null) return ApiFailure(404, "unknown background");
                Backgrounds.SelectedItem = target;
                return ApiStatus(200);
            }

            case "/api/privacy":
                IsPrivacyOn = (query.GetValueOrDefault("state") ?? "toggle").ToLowerInvariant() switch
                {
                    "on" or "true" or "1" => true,
                    "off" or "false" or "0" => false,
                    _ => !IsPrivacyOn,
                };
                return ApiStatus(200);

            case "/api/break":
            {
                string state = (query.GetValueOrDefault("state") ?? "on").ToLowerInvariant();
                if (state is "off" or "false" or "0")
                {
                    if (IsBreakActive) IsPrivacyOn = false;
                    return ApiStatus(200);
                }
                BeginBreak();
                return ApiStatus(200);
            }

            case "/api/profile":
                return ApplyProfile(query.GetValueOrDefault("name") ?? string.Empty)
                    ? ApiStatus(200)
                    : ApiFailure(404, "unknown profile");

            case "/api/filter":
            {
                string id = query.GetValueOrDefault("id") ?? string.Empty;
                int index = Array.FindIndex(ColorFilter.All, k => k.ToString().Equals(id, StringComparison.OrdinalIgnoreCase));
                if (index < 0) return ApiFailure(404, "unknown filter");
                ColorFilterIndex = index;
                if (int.TryParse(query.GetValueOrDefault("strength"), out int strength))
                    ColorFilterStrength = strength;
                return ApiStatus(200);
            }

            default:
                return ApiFailure(404, "unknown endpoint");
        }
    }

    private static ApiResult ApiFailure(int status, string message) => LocalApiServer.Error(status, message);

    private ApiResult ApiStatus(int status) => new(status, WriteApiStatus);

    private void WriteApiStatus(Utf8JsonWriter json)
    {
        json.WriteBoolean("ok", true);
        json.WriteString("version", VersionNumber);
        json.WriteBoolean("phoneConnected", _phoneConnected);
        json.WriteString("teleport", _pipeline.Teleport.Current.ToString().ToLowerInvariant());
        json.WriteBoolean("canTeleport", CanTeleport());
        json.WriteString("effect", TeleportStyles.SelectedItem?.Id);
        json.WriteBoolean("random", TeleportStyles.RandomMode);
        json.WriteBoolean("privacy", IsPrivacyOn);
        json.WriteBoolean("break", IsBreakActive);
        json.WriteString("profile", SelectedProfile);
        json.WriteString("filter", ColorFilter.All[ColorFilterIndex].ToString().ToLowerInvariant());

        json.WriteStartArray("profiles");
        foreach (var profile in Profiles)
            json.WriteStringValue(profile);
        json.WriteEndArray();

        var items = Backgrounds.Items;
        json.WriteNumber("background", Backgrounds.SelectedItem is { } selected ? items.IndexOf(selected) : -1);

        json.WriteStartArray("effects");
        foreach (var item in TeleportStyles.Items)
        {
            json.WriteStartObject();
            json.WriteString("id", item.Id);
            json.WriteString("name", item.Name);
            json.WriteEndObject();
        }
        json.WriteEndArray();

        json.WriteStartArray("backgrounds");
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            json.WriteStartObject();
            json.WriteNumber("index", i);
            json.WriteString("kind", item.IsNone ? "none" : item.IsBlur ? "blur" : item.IsColor ? "color" : item.IsVideo ? "video" : "image");
            json.WriteString("name", item.Name);
            json.WriteEndObject();
        }
        json.WriteEndArray();
    }
}
