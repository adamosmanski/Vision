namespace Vision.Mobile.Camera;

public sealed record ResolutionOption(int Width, int Height)
{
    public string Label => $"{Height}p";

    public string Size => $"{Width}×{Height}";

    public override string ToString() => Size;
}
