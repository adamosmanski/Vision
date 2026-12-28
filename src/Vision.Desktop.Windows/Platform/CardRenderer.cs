using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vision.Desktop.Windows.Platform;

internal static class CardRenderer
{
    private static readonly FontFamily Font = new("Segoe UI, Microsoft YaHei UI, Yu Gothic UI, Malgun Gothic, Nirmala UI");

    public static byte[] Render(string title, string? subtitle, int width, int height)
    {
        double scale = height / 720.0;
        double maxWidth = width * 0.84;
        var culture = CultureInfo.CurrentUICulture;
        var bold = new Typeface(Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var regular = new Typeface(Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        var muted = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255));
        muted.Freeze();

        var titleText = new FormattedText(title, culture, FlowDirection.LeftToRight, bold, 72 * scale, Brushes.White, 1.0)
        {
            TextAlignment = TextAlignment.Center,
            MaxTextWidth = maxWidth,
        };
        FormattedText? subtitleText = string.IsNullOrEmpty(subtitle) ? null
            : new FormattedText(subtitle, culture, FlowDirection.LeftToRight, regular, 40 * scale, muted, 1.0)
            {
                TextAlignment = TextAlignment.Center,
                MaxTextWidth = maxWidth,
            };

        double gap = 18 * scale;
        double total = titleText.Height + (subtitleText is null ? 0 : gap + subtitleText.Height);
        double top = (height - total) / 2;
        double left = (width - maxWidth) / 2;

        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawText(titleText, new Point(left, top));
            if (subtitleText is not null)
                context.DrawText(subtitleText, new Point(left, top + titleText.Height + gap));
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var pixels = new byte[width * height * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        return pixels;
    }
}
