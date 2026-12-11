namespace Vision.Desktop.Effects;

public readonly record struct TeleportFrame(bool IsActive, bool IsHidden, float Progress)
{
    public static TeleportFrame None => new(false, false, 0f);
    public static TeleportFrame Hidden => new(true, true, 1f);

    public static TeleportFrame At(float progress) => new(true, false, Math.Clamp(progress, 0f, 1f));
}
