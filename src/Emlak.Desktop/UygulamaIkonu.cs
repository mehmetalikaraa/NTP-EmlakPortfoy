using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Emlak.Desktop;

/// <summary>Pencere simgesini kodla üretir (indigo yuvarlak kare üzerinde beyaz ev glifi).</summary>
public static class UygulamaIkonu
{
    public static ImageSource? Olustur()
    {
        try
        {
            const int boyut = 64;
            var gorsel = new DrawingVisual();
            using (var dc = gorsel.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0x4F, 0x46, 0xE5)), null, new Rect(0, 0, boyut, boyut), 14, 14);
                var yazi = new FormattedText("", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe MDL2 Assets"), 36, Brushes.White, 1.0);
                dc.DrawText(yazi, new Point((boyut - yazi.Width) / 2, (boyut - yazi.Height) / 2));
            }
            var bmp = new RenderTargetBitmap(boyut, boyut, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(gorsel);
            bmp.Freeze();
            return bmp;
        }
        catch (Exception)
        {
            return null; // simge üretilemezse varsayılan simgeyle devam
        }
    }
}
