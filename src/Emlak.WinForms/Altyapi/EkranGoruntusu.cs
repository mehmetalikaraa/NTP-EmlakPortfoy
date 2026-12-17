using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Emlak.WinForms.Altyapi;

/// <summary>Geliştirme aracı: EMLAK_EKRAN ortam değişkeni bir klasör adıysa her sayfanın PNG görüntüsünü oraya kaydeder ve kapanır.</summary>
internal static class EkranGoruntusu
{
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

    public static string? Klasor => Environment.GetEnvironmentVariable("EMLAK_EKRAN") is { Length: > 0 } k ? k : null;

    public static void Kaydet(Form form, string ad)
    {
        var klasor = Klasor!;
        Directory.CreateDirectory(klasor);
        using var bmp = new Bitmap(form.Width, form.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            var hdc = g.GetHdc();
            try { PrintWindow(form.Handle, hdc, 2); } finally { g.ReleaseHdc(hdc); }
        }
        bmp.Save(Path.Combine(klasor, ad + ".png"), ImageFormat.Png);
    }
}
