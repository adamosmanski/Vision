using OpenCvSharp;

namespace Vision.Desktop.Core.Video;

public enum WatermarkCorner
{
    TopLeft = 0,
    TopRight = 1,
    BottomLeft = 2,
    BottomRight = 3,
}

public sealed class Watermark : IDisposable
{
    private readonly Lock _gate = new();
    private readonly Mat _blend = new();
    private Mat? _color;
    private Mat? _inverse;
    private Rect _area;

    public void Configure(Mat? source, WatermarkCorner corner, int sizePercent, int opacity, int width, int height)
    {
        lock (_gate)
        {
            Clear();
            if (source is null || source.Empty() || width <= 0 || height <= 0) return;

            int targetWidth = Math.Max(16, width * Math.Clamp(sizePercent, 5, 40) / 100);
            int targetHeight = Math.Max(8, (int)Math.Round(source.Height * (double)targetWidth / source.Width));
            int margin = Math.Max(8, width / 40);
            if (targetWidth + margin * 2 > width || targetHeight + margin * 2 > height) return;

            using var resized = new Mat();
            Cv2.Resize(source, resized, new Size(targetWidth, targetHeight), 0, 0, InterpolationFlags.Area);
            using var bgra = ToBgra(resized);
            var channels = Cv2.Split(bgra);
            try
            {
                using var bgr = new Mat();
                Cv2.Merge([channels[0], channels[1], channels[2]], bgr);
                using var alpha = new Mat();
                channels[3].ConvertTo(alpha, MatType.CV_8UC1, Math.Clamp(opacity, 0, 100) / 100.0);
                using var alpha3 = new Mat();
                Cv2.CvtColor(alpha, alpha3, ColorConversionCodes.GRAY2BGR);

                _color = new Mat();
                Cv2.Multiply(bgr, alpha3, _color, 1 / 255.0);
                _inverse = new Mat();
                Cv2.BitwiseNot(alpha3, _inverse);
            }
            finally
            {
                foreach (var channel in channels)
                    channel.Dispose();
            }

            bool right = corner is WatermarkCorner.TopRight or WatermarkCorner.BottomRight;
            bool bottom = corner is WatermarkCorner.BottomLeft or WatermarkCorner.BottomRight;
            int x = right ? width - margin - targetWidth : margin;
            int y = bottom ? height - margin - targetHeight : margin;
            _area = new Rect(x, y, targetWidth, targetHeight);
        }
    }

    public void Apply(Mat frame)
    {
        lock (_gate)
        {
            if (_color is null || _inverse is null) return;
            if (_area.Right > frame.Width || _area.Bottom > frame.Height) return;

            using var region = new Mat(frame, _area);
            Cv2.Multiply(region, _inverse, _blend, 1 / 255.0);
            Cv2.Add(_blend, _color, region);
        }
    }

    private static Mat ToBgra(Mat image)
    {
        var result = new Mat();
        switch (image.Channels())
        {
            case 4:
                image.CopyTo(result);
                break;
            case 3:
                Cv2.CvtColor(image, result, ColorConversionCodes.BGR2BGRA);
                break;
            default:
                Cv2.CvtColor(image, result, ColorConversionCodes.GRAY2BGRA);
                break;
        }
        return result;
    }

    private void Clear()
    {
        _color?.Dispose();
        _inverse?.Dispose();
        _color = null;
        _inverse = null;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            Clear();
            _blend.Dispose();
        }
    }
}
