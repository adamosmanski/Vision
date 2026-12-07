using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Media.Imaging;

namespace Vision.Desktop.Imaging;

public static class JpegDecoder
{
    public static BitmapSource Decode(byte[] jpeg)
    {
        var image = new BitmapImage();
        using (var ms = new MemoryStream(jpeg))
        {
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = ms;
            image.EndInit();
        }
        image.Freeze();
        return image;
    }
}
