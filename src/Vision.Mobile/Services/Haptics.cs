#if ANDROID
using Android.Content;
using Android.OS;
using Android.Runtime;
#endif

namespace Vision.Mobile.Services;

public enum HapticKind
{
    Tick,
    Click,
    Heavy,
}

/// <summary>
/// Wibracje przy akcjach. Na Androidzie używa bezpośrednio wibratora z gotowymi efektami systemowymi –
/// standardowe HapticFeedback z MAUI na wielu telefonach jest niewyczuwalne.
/// </summary>
public static class Haptics
{
    public static void Play(HapticKind kind = HapticKind.Click)
    {
        try
        {
#if ANDROID
            PlayAndroid(kind);
#else
            HapticFeedback.Default.Perform(kind == HapticKind.Heavy ? HapticFeedbackType.LongPress : HapticFeedbackType.Click);
#endif
        }
        catch (Exception)
        {
            // Brak wibracji nie może przerwać działania aplikacji.
        }
    }

#if ANDROID
    private static Vibrator? _vibrator;

    private static void PlayAndroid(HapticKind kind)
    {
        var vibrator = _vibrator ??= GetVibrator();
        if (vibrator is null || !vibrator.HasVibrator) return;

        if (OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            var effect = kind switch
            {
                HapticKind.Tick => VibrationEffect.EffectTick,
                HapticKind.Heavy => VibrationEffect.EffectHeavyClick,
                _ => VibrationEffect.EffectClick,
            };
            vibrator.Vibrate(VibrationEffect.CreatePredefined(effect));
            return;
        }

        long ms = kind switch
        {
            HapticKind.Tick => 10,
            HapticKind.Heavy => 40,
            _ => 20,
        };

        if (OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            vibrator.Vibrate(VibrationEffect.CreateOneShot(ms, VibrationEffect.DefaultAmplitude));
        }
        else
        {
#pragma warning disable CA1422, CS0618
            vibrator.Vibrate(ms);
#pragma warning restore CA1422, CS0618
        }
    }

    private static Vibrator? GetVibrator()
    {
        var context = Android.App.Application.Context;

        if (OperatingSystem.IsAndroidVersionAtLeast(31))
            return context.GetSystemService(Context.VibratorManagerService)?.JavaCast<VibratorManager>()?.DefaultVibrator;

#pragma warning disable CA1422, CS0618
        return context.GetSystemService(Context.VibratorService)?.JavaCast<Vibrator>();
#pragma warning restore CA1422, CS0618
    }
#endif
}
