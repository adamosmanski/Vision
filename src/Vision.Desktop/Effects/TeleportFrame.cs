namespace Vision.Desktop.Effects;

public readonly record struct TeleportFrame(bool IsActive, bool IsHidden, float Tint, float Squeeze, float Opacity, float Glow)
{
    public static TeleportFrame None => new(false, false, 0, 1, 1, 0);
    public static TeleportFrame Hidden => new(true, true, 0, 1, 0, 0);

    public static TeleportFrame At(float p)
    {
        if (p < 0.3f) 
        {
            float t = p / 0.3f;
            float tint = 0.8f * t * (0.5f + 0.5f * MathF.Sin(t * 6f * MathF.PI));
            return new(true, false, tint, 1f, 1f, 0.25f * tint);
        }

        if (p < 0.7f)
        {
            float e = Smooth((p - 0.3f) / 0.4f);
            return new(true, false, 0.6f + 0.4f * e, 1f - 0.85f * e, 1f, 0.5f * e);
        }

        float k = (p - 0.7f) / 0.3f;
        float fade = 1f - k * k;
        return new(true, false, 1f, 0.15f * (1f - k) + 0.02f, fade, fade);
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}