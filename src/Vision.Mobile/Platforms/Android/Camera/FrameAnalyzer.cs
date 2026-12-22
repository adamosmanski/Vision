using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

using Android.Graphics;
using Android.Runtime;

using AndroidX.Camera.Core;

using ZXing;
using ZXing.Common;

using Vision.Mobile.Camera;
using Vision.Protocol.Diagnostics;

namespace Vision.Mobile.Platforms.Camera;

public class FrameAnalyzer : Java.Lang.Object, ImageAnalysis.IAnalyzer
{
    private const int Workers = 3;

    private sealed class Slot
    {
        public byte[] Nv21 = Array.Empty<byte>();
        public readonly MemoryStream Jpeg = new();
    }

    private readonly Action<byte[], int> _onFrame;
    private readonly Action<byte[], int, bool>? _onVideo;
    private H264Encoder? _encoder;
    private readonly Action<string>? _onCode;
    private readonly BarcodeReaderGeneric? _reader;
    private byte[] _luminance = Array.Empty<byte>();
    private long _lastScan;
    private readonly ConcurrentQueue<Slot> _freeSlots = new();
    private readonly object _orderLock = new();
    private long _seq;
    private long _lastDelivered;

    public FrameAnalyzer(Action<byte[], int> onFrame, Action<string>? onCode = null, Action<byte[], int, bool>? onVideo = null)
    {
        _onFrame = onFrame;
        _onCode = onCode;
        _onVideo = onVideo;
        if (onCode is not null)
            _reader = new BarcodeReaderGeneric
            {
                AutoRotate = true,
                Options = new DecodingOptions { PossibleFormats = [BarcodeFormat.QR_CODE], TryHarder = true },
            };
        for (var i = 0; i < Workers; i++)
            _freeSlots.Enqueue(new Slot());
    }

    public Android.Util.Size? DefaultTargetResolution => null;
    public int TargetCoordinateSystem => ImageAnalysis.CoordinateSystemOriginal;
    public void UpdateTransform(Android.Graphics.Matrix? matrix) { }

    public void Analyze(IImageProxy? image)
    {
        if (image is null) return;

        if (_onCode is not null)
        {
            Scan(image);
            return;
        }

        if (_onVideo is not null && VideoEncoding.UseH264)
        {
            EncodeVideo(image);
            return;
        }

        if (_encoder is not null)
        {
            _encoder.Dispose();
            _encoder = null;
        }

        if (!_freeSlots.TryDequeue(out var slot))
        {
            image.Close();
            return;
        }

        var sw = Stopwatch.StartNew();
        int width = 0, height = 0, rotation = 0;
        long seq = ++_seq;

        try
        {
            width = image.Width;
            height = image.Height;
            rotation = image.ImageInfo?.RotationDegrees ?? 0;
            FillNv21(image, slot, width, height);
        }
        catch
        {
            _freeSlots.Enqueue(slot);
            throw;
        }
        finally
        {
            image.Close();
        }

        CameraStats.CopyMs = CameraStats.CopyMs * 0.9 + sw.Elapsed.TotalMilliseconds * 0.1;

        Task.Run(() => Encode(slot, width, height, rotation, seq));
    }

    private void Encode(Slot slot, int width, int height, int rotation, long seq)
    {
        try
        {
            var sw = Stopwatch.StartNew();

            using var yuv = new YuvImage(slot.Nv21, ImageFormatType.Nv21, width, height, null);
            slot.Jpeg.SetLength(0);
            yuv.CompressToJpeg(
                new Android.Graphics.Rect(0, 0, width, height),
                CameraSettings.JpegQuality, slot.Jpeg);

            var jpeg = slot.Jpeg.ToArray();
            CameraStats.JpegMs = CameraStats.JpegMs * 0.9 + sw.Elapsed.TotalMilliseconds * 0.1;

            lock (_orderLock)
            {
                if (seq <= _lastDelivered) return;
                _lastDelivered = seq;
            }

            _onFrame(jpeg, rotation);
        }
        finally
        {
            _freeSlots.Enqueue(slot);
        }
    }

    private void EncodeVideo(IImageProxy image)
    {
        try
        {
            var sw = Stopwatch.StartNew();
            _encoder ??= new H264Encoder(_onVideo!);
            _encoder.Encode(image, image.ImageInfo?.RotationDegrees ?? 0, VideoEncoding.TakeKeyframeRequest());
            CameraStats.JpegMs = CameraStats.JpegMs * 0.9 + sw.Elapsed.TotalMilliseconds * 0.1;
        }
        catch (Exception ex) when (ex is Java.Lang.Exception or InvalidOperationException)
        {
            AppLog.Warn("H.264 encoder failed, switching to JPEG", ex);
            _encoder?.Dispose();
            _encoder = null;
            VideoEncoding.ReportFailure();
        }
        finally
        {
            image.Close();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _encoder?.Dispose();
            _encoder = null;
        }
        base.Dispose(disposing);
    }

    private void Scan(IImageProxy image)
    {
        try
        {
            long now = Environment.TickCount64;
            if (now - _lastScan < 150) return;
            _lastScan = now;

            int width = image.Width;
            int height = image.Height;
            var plane = image.GetPlanes()![0]!;
            if (_luminance.Length != width * height) _luminance = new byte[width * height];

            var address = JNIEnv.GetDirectBufferAddress(plane.Buffer!.Handle);
            if (plane.RowStride == width)
                Marshal.Copy(address, _luminance, 0, width * height);
            else
                for (int row = 0; row < height; row++)
                    Marshal.Copy(address + row * plane.RowStride, _luminance, row * width, width);

            var source = new PlanarYUVLuminanceSource(_luminance, width, height, 0, 0, width, height, false);
            if (_reader!.Decode(source)?.Text is { Length: > 0 } text)
                _onCode!(text);
        }
        catch (Exception)
        {
        }
        finally
        {
            image.Close();
        }
    }

    private static void FillNv21(IImageProxy image, Slot slot, int width, int height)
    {
        var planes = image.GetPlanes()!;
        var yPlane = planes[0]!;
        var uPlane = planes[1]!;
        var vPlane = planes[2]!;

        int ySize = width * height;
        int total = ySize * 3 / 2;
        if (slot.Nv21.Length != total) slot.Nv21 = new byte[total];
        var nv21 = slot.Nv21;

        var yAddr = JNIEnv.GetDirectBufferAddress(yPlane.Buffer!.Handle);
        var uAddr = JNIEnv.GetDirectBufferAddress(uPlane.Buffer!.Handle);
        var vAddr = JNIEnv.GetDirectBufferAddress(vPlane.Buffer!.Handle);

        if (yPlane.RowStride == width)
            Marshal.Copy(yAddr, nv21, 0, ySize);
        else
            for (int row = 0; row < height; row++)
                Marshal.Copy(yAddr + row * yPlane.RowStride, nv21, row * width, width);

        int chromaRows = height / 2;
        int chromaCols = width / 2;
        int vRow = vPlane.RowStride, uRow = uPlane.RowStride;
        int vPix = vPlane.PixelStride, uPix = uPlane.PixelStride;

        if (vPix == 2 && uPix == 2)
        {
            for (int row = 0; row < chromaRows; row++)
            {
                int count = row == chromaRows - 1 ? width - 1 : width;
                Marshal.Copy(vAddr + row * vRow, nv21, ySize + row * width, count);
            }
            nv21[total - 1] =
                Marshal.ReadByte(uAddr + (chromaRows - 1) * uRow + (chromaCols - 1) * 2);
        }
        else
        {
            int index = ySize;
            for (int row = 0; row < chromaRows; row++)
                for (int col = 0; col < chromaCols; col++)
                {
                    nv21[index++] = Marshal.ReadByte(vAddr + row * vRow + col * vPix);
                    nv21[index++] = Marshal.ReadByte(uAddr + row * uRow + col * uPix);
                }
        }
    }
}