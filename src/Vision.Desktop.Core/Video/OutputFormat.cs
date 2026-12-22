namespace Vision.Desktop.Core.Video;

public static class OutputFormat
{
    public const int BaseWidth = 1280;
    public const int BaseHeight = 720;
    public const float FrameRate = 30;

    public static IReadOnlyList<int> SupportedHeights { get; } = [720, 1080];

    public static int Width { get; private set; } = BaseWidth;

    public static int Height { get; private set; } = BaseHeight;

    public static int Stride => Width * 3;

    public static int BufferSize => Stride * Height;

    public static float Scale => Height / (float)BaseHeight;

    public static void Configure(int height)
    {
        if (!SupportedHeights.Contains(height))
            height = BaseHeight;
        Height = height;
        Width = height * 16 / 9;
    }
}
