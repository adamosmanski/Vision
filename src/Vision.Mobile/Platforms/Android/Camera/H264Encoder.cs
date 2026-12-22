using Android.Media;
using Android.OS;
using Android.Runtime;

using AndroidX.Camera.Core;

using Vision.Mobile.Camera;

namespace Vision.Mobile.Platforms.Camera;

public sealed unsafe class H264Encoder : IDisposable
{
    private const string Mime = "video/avc";
    private const int InputTimeoutUs = 10_000;
    private const int KeyframeSeconds = 2;
    private const int TryAgainLater = -1;
    private const double BitsPerPixel = 0.1;
    private const int MinBitrate = 800_000;
    private const int MaxBitrate = 20_000_000;

    private readonly Action<byte[], int, bool> _onPacket;
    private readonly MediaCodec.BufferInfo _info = new();
    private MediaCodec? _codec;
    private int _width;
    private int _height;
    private int _bitrate;
    private byte[]? _config;
    private long _started;

    public H264Encoder(Action<byte[], int, bool> onPacket) => _onPacket = onPacket;

    public static bool CheckSupport()
    {
        try
        {
            using var list = new MediaCodecList(MediaCodecListKind.RegularCodecs);
            using var format = MediaFormat.CreateVideoFormat(Mime, 1280, 720)!;
            format.SetInteger(MediaFormat.KeyColorFormat, (int)MediaCodecCapabilities.Formatyuv420flexible);
            return list.FindEncoderForFormat(format) is not null;
        }
        catch (Java.Lang.Exception)
        {
            return false;
        }
    }

    public void Encode(IImageProxy image, int rotation, bool keyframe)
    {
        int width = image.Width, height = image.Height;
        if (_codec is null || width != _width || height != _height)
            Configure(width, height);
        var codec = _codec!;

        int target = Bitrate(width, height);
        if (Math.Abs(target - _bitrate) > _bitrate / 20)
        {
            _bitrate = target;
            using var bitrate = new Bundle();
            bitrate.PutInt(MediaCodec.ParameterKeyVideoBitrate, target);
            codec.SetParameters(bitrate);
        }

        if (keyframe)
        {
            using var sync = new Bundle();
            sync.PutInt(MediaCodec.ParameterKeyRequestSyncFrame, 0);
            codec.SetParameters(sync);
        }

        int index = codec.DequeueInputBuffer(InputTimeoutUs);
        if (index >= 0)
        {
            using var input = codec.GetInputImage(index) ?? throw new InvalidOperationException("The encoder gave no input image.");
            Copy(image, input, width, height);
            long timeUs = (Java.Lang.JavaSystem.NanoTime() - _started) / 1000;
            codec.QueueInputBuffer(index, 0, width * height * 3 / 2, timeUs, 0);
        }

        Drain(codec, rotation);
    }

    private void Configure(int width, int height)
    {
        Release();
        _bitrate = Bitrate(width, height);

        using var format = MediaFormat.CreateVideoFormat(Mime, width, height)!;
        format.SetInteger(MediaFormat.KeyColorFormat, (int)MediaCodecCapabilities.Formatyuv420flexible);
        format.SetInteger(MediaFormat.KeyBitRate, _bitrate);
        format.SetInteger(MediaFormat.KeyFrameRate, Math.Max(15, CameraSettings.FrameRate));
        format.SetInteger(MediaFormat.KeyIFrameInterval, KeyframeSeconds);
        format.SetInteger(MediaFormat.KeyPriority, 0);
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
            format.SetInteger(MediaFormat.KeyMaxBFrames, 0);

        var codec = MediaCodec.CreateEncoderByType(Mime)!;
        codec.Configure(format, null, null, MediaCodecConfigFlags.Encode);
        codec.Start();

        _codec = codec;
        _width = width;
        _height = height;
        _config = null;
        _started = Java.Lang.JavaSystem.NanoTime();
    }

    private static int Bitrate(int width, int height)
    {
        double bits = width * (double)height * Math.Max(15, CameraSettings.FrameRate) * BitsPerPixel * CameraSettings.JpegQuality / 70.0 * BitrateControl.Factor;
        return (int)Math.Clamp(bits, MinBitrate, MaxBitrate);
    }

    private void Drain(MediaCodec codec, int rotation)
    {
        while (true)
        {
            int index = codec.DequeueOutputBuffer(_info, 0);
            if (index == TryAgainLater) return;
            if (index < 0) continue;

            try
            {
                if (_info.Size <= 0 || codec.GetOutputBuffer(index) is not { } buffer) continue;

                var data = new byte[_info.Size];
                buffer.Position(_info.Offset);
                buffer.Get(data, 0, _info.Size);

                if (_info.Flags.HasFlag(MediaCodecBufferFlags.CodecConfig))
                {
                    _config = data;
                    continue;
                }

                bool key = _info.Flags.HasFlag(MediaCodecBufferFlags.KeyFrame);
                if (key && _config is { } config)
                {
                    var joined = new byte[config.Length + data.Length];
                    config.CopyTo(joined, 0);
                    data.CopyTo(joined, config.Length);
                    data = joined;
                }
                _onPacket(data, rotation, key);
            }
            finally
            {
                codec.ReleaseOutputBuffer(index, false);
            }
        }
    }

    private static void Copy(IImageProxy source, Android.Media.Image target, int width, int height)
    {
        var from = source.GetPlanes()!;
        var to = target.GetPlanes()!;
        for (int plane = 0; plane < 3; plane++)
        {
            int w = plane == 0 ? width : width / 2;
            int h = plane == 0 ? height : height / 2;
            var src = from[plane]!;
            var dst = to[plane]!;
            CopyPlane(
                (byte*)JNIEnv.GetDirectBufferAddress(src.Buffer!.Handle), src.RowStride, src.PixelStride,
                (byte*)JNIEnv.GetDirectBufferAddress(dst.Buffer!.Handle), dst.RowStride, dst.PixelStride,
                w, h);
        }
    }

    private static void CopyPlane(byte* src, int srcRow, int srcPixel, byte* dst, int dstRow, int dstPixel, int width, int height)
    {
        if (srcPixel == 1 && dstPixel == 1)
        {
            for (int row = 0; row < height; row++)
                Buffer.MemoryCopy(src + (long)row * srcRow, dst + (long)row * dstRow, width, width);
            return;
        }

        for (int row = 0; row < height; row++)
        {
            byte* s = src + (long)row * srcRow;
            byte* d = dst + (long)row * dstRow;
            for (int col = 0; col < width; col++)
                d[col * dstPixel] = s[col * srcPixel];
        }
    }

    private void Release()
    {
        if (_codec is not { } codec) return;
        _codec = null;
        try
        {
            codec.Stop();
        }
        catch (Java.Lang.Exception)
        {
        }
        codec.Release();
        codec.Dispose();
    }

    public void Dispose()
    {
        Release();
        _info.Dispose();
    }
}
