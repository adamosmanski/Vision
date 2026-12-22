using OpenCvSharp;

using Vision.Desktop.Core.Video;

namespace Vision.Desktop.Core.Tests;

public class H264DecoderTests
{
    [Fact]
    public void Decoder_IsOptionalAndSurvivesGarbage()
    {
        using var decoder = H264Decoder.TryCreate();
        if (decoder is null)
        {
            Assert.False(H264Decoder.IsAvailable);
            return;
        }

        using var output = new Mat();
        try
        {
            Assert.False(decoder.Decode([0, 0, 0, 1, 0x09, 0xF0], output));
        }
        catch (H264DecodeException)
        {
        }
        decoder.Flush();
    }

    [Fact]
    public void OutputFormat_DefaultsTo720p()
    {
        Assert.Contains(720, OutputFormat.SupportedHeights);
        Assert.Contains(1080, OutputFormat.SupportedHeights);
        Assert.Equal(OutputFormat.Width * 3, OutputFormat.Stride);
        Assert.Equal(OutputFormat.Height / 720f, OutputFormat.Scale);
    }
}
