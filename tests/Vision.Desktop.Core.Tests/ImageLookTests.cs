using OpenCvSharp;

using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Tests;

public class ImageLookTests
{
    private static Mat Gradient()
    {
        var mat = new Mat(90, 160, MatType.CV_8UC3);
        int rows = mat.Rows, cols = mat.Cols;
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
                mat.Set(y, x, new Vec3b((byte)(x * 255 / 159), (byte)(y * 255 / 89), 128));
        return mat;
    }

    [Fact]
    public void NoFilter_LeavesTheFrameUnchanged()
    {
        using var frame = Gradient();
        using var copy = frame.Clone();
        using var filter = new ColorFilter();

        filter.Apply(frame);

        Assert.Equal(0, Cv2.Norm(frame, copy, NormTypes.L1));
    }

    [Theory]
    [InlineData(ColorFilterKind.Warm)]
    [InlineData(ColorFilterKind.Cool)]
    [InlineData(ColorFilterKind.BlackWhite)]
    [InlineData(ColorFilterKind.Sepia)]
    [InlineData(ColorFilterKind.Vintage)]
    [InlineData(ColorFilterKind.Vivid)]
    [InlineData(ColorFilterKind.Cinematic)]
    public void EveryFilter_ChangesTheFrame(ColorFilterKind kind)
    {
        using var frame = Gradient();
        using var copy = frame.Clone();
        using var filter = new ColorFilter { Kind = kind };

        filter.Apply(frame);

        Assert.True(Cv2.Norm(frame, copy, NormTypes.L1) > 0);
    }

    [Fact]
    public void BlackAndWhite_MakesEveryChannelEqual()
    {
        using var frame = Gradient();
        using var filter = new ColorFilter { Kind = ColorFilterKind.BlackWhite };

        filter.Apply(frame);

        var pixel = frame.Get<Vec3b>(40, 80);
        Assert.Equal(pixel.Item0, pixel.Item1);
        Assert.Equal(pixel.Item1, pixel.Item2);
    }

    [Fact]
    public void ZeroStrength_LeavesTheFrameUnchanged()
    {
        using var frame = Gradient();
        using var copy = frame.Clone();
        using var filter = new ColorFilter { Kind = ColorFilterKind.Sepia, Strength = 0 };

        filter.Apply(frame);

        Assert.Equal(0, Cv2.Norm(frame, copy, NormTypes.L1));
    }

    [Fact]
    public void LowLight_BrightensADarkFrame()
    {
        using var frame = new Mat(90, 160, MatType.CV_8UC3, new Scalar(30, 30, 30));
        using var enhancer = new ImageEnhancer { LowLight = true };

        for (int i = 0; i < 60; i++)
        {
            frame.SetTo(new Scalar(30, 30, 30));
            enhancer.Apply(frame);
        }

        Assert.True(Cv2.Mean(frame).Val0 > 40);
    }

    [Fact]
    public void LowLight_SurvivesTheLightChangingBackAndForth()
    {
        using var frame = new Mat(90, 160, MatType.CV_8UC3);
        using var enhancer = new ImageEnhancer { LowLight = true };

        for (int round = 0; round < 3; round++)
        {
            foreach (var level in new[] { 20, 200 })
            {
                for (int i = 0; i < 60; i++)
                {
                    frame.SetTo(new Scalar(level, level, level));
                    enhancer.Apply(frame);
                }
            }
            enhancer.LowLight = false;
            enhancer.LowLight = true;
        }

        frame.SetTo(new Scalar(20, 20, 20));
        enhancer.Apply(frame);
        Assert.False(frame.IsDisposed);
    }

    [Fact]
    public void SkinSmoothing_KeepsTheFrameSize()
    {
        using var frame = Gradient();
        using var enhancer = new ImageEnhancer { SkinSmoothing = 80 };

        enhancer.Apply(frame);

        Assert.Equal(new Size(160, 90), frame.Size());
        Assert.Equal(MatType.CV_8UC3, frame.Type());
    }

    [Fact]
    public void BreakCard_IsDrawnOverTheCurtain()
    {
        var frame = new byte[OutputFormat.BufferSize];
        Array.Fill(frame, (byte)200);
        var card = new byte[OutputFormat.Width * OutputFormat.Height * 4];
        int center = (OutputFormat.Height / 2 * OutputFormat.Width + OutputFormat.Width / 2) * 4;
        card[center] = card[center + 1] = card[center + 2] = card[center + 3] = 255;

        using var curtain = new PrivacyCurtain { Mode = PrivacyMode.Card };
        curtain.SetCard(card);
        var output = curtain.Apply(frame);

        int pixel = (OutputFormat.Height / 2 * OutputFormat.Width + OutputFormat.Width / 2) * 3;
        Assert.Equal(255, output[pixel]);
        Assert.True(output[0] < 200);
    }
}
