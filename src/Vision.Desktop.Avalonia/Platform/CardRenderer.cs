using System.Globalization;
using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Vision.Desktop.Avalonia.Platform;

internal static class CardRenderer
{
    public static byte[] Render(string title, string? subtitle, int width, int height)
    {
        double scale = height / 720.0;
        double maxWidth = width * 0.84;
        var culture = CultureInfo.CurrentUICulture;
        var bold = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
        var regular = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Normal);
        var muted = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255));

        var titleText = new FormattedText(title, culture, FlowDirection.LeftToRight, bold, 72 * scale, Brushes.White)
        {
            TextAlignment = TextAlignment.Center,
            MaxTextWidth = maxWidth,
        };
        FormattedText? subtitleText = string.IsNullOrEmpty(subtitle) ? null
            : new FormattedText(subtitle, culture, FlowDirection.LeftToRight, regular, 40 * scale, muted)
            {
                TextAlignment = TextAlignment.Center,
                MaxTextWidth = maxWidth,
            };

        double gap = 18 * scale;
        double total = titleText.Height + (subtitleText is null ? 0 : gap + subtitleText.Height);
        double top = (height - total) / 2;
        double left = (width - maxWidth) / 2;

        using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.DrawText(titleText, new Point(left, top));
            if (subtitleText is not null)
                context.DrawText(subtitleText, new Point(left, top + titleText.Height + gap));
        }

        var pixels = new byte[width * height * 4];
        var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, width, height), handle.AddrOfPinnedObject(), pixels.Length, width * 4);
        }
        finally
        {
            handle.Free();
        }
        return pixels;
    }
}
