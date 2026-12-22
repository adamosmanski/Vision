namespace Vision.Mobile.Services;

public static class ScreenDimmer
{
    public static void Set(bool dim) => SetBrightness(dim ? 0.01f : null);

    public static void SetBrightness(float? brightness)
    {
#if ANDROID
        try
        {
            var window = Platform.CurrentActivity?.Window;
            var attributes = window?.Attributes;
            if (window is null || attributes is null) return;

            attributes.ScreenBrightness = brightness ?? -1f;
            window.Attributes = attributes;
        }
        catch (Exception)
        {
        }
#endif
    }
}
