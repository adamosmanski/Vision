using Vision.Protocol.Session;

namespace Vision.Protocol.Tests;

public sealed class VideoMessagesTests
{
    [Fact]
    public void VideoFrame_RoundTrips()
    {
        byte[] data = [0, 0, 0, 1, 0x67, 0x42, 0x00, 0x1F];
        var payload = Messages.EncodeVideoFrame(42, 90, keyframe: true, data);

        Assert.True(Messages.TryDecodeVideoFrame(payload, out uint number, out int rotation, out bool keyframe, out var decoded));
        Assert.Equal(42u, number);
        Assert.Equal(90, rotation);
        Assert.True(keyframe);
        Assert.Equal(data, decoded.ToArray());
    }

    [Fact]
    public void VideoFrame_RejectsBadInput()
    {
        Assert.False(Messages.TryDecodeVideoFrame(new byte[Messages.VideoHeaderSize], out _, out _, out _, out _));
        var payload = Messages.EncodeVideoFrame(1, 45, false, [1, 2, 3]);
        Assert.False(Messages.TryDecodeVideoFrame(payload, out _, out _, out _, out _));
    }

    [Fact]
    public void Capabilities_RoundTrip()
    {
        var capabilities = new Capabilities([VideoCodecs.Jpeg, VideoCodecs.H264], VideoCodecs.H264, 1080);
        var decoded = Messages.DecodeCapabilities(Messages.EncodeCapabilities(capabilities));

        Assert.NotNull(decoded);
        Assert.Equal(capabilities.Codecs, decoded!.Codecs);
        Assert.Equal(VideoCodecs.H264, decoded.Codec);
        Assert.Equal(1080, decoded.PreferredHeight);
        Assert.Null(Messages.DecodeCapabilities("not json"u8.ToArray()));
    }
}
