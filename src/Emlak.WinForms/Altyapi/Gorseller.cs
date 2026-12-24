using System.Collections.Concurrent;
using System.Drawing.Drawing2D;
using System.IO;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// İlan fotoğraflarını diskten okur. Dosya kilitlenmesin diye belleğe kopyalanır; WebP gibi GDI+'ın açamadığı
/// biçimlerde null döner. Liste için küçük resimler (kapak) önbellekte tutulur.
/// </summary>
public static class Gorseller
{
    /// <summary>Liste satırındaki küçük kapak; ekran ölçeğine çevrilmiş pikseldir.</summary>
    public static readonly Size KapakBoyutu = Tasarim.Olcek(new Size(150, 100));

    /// <summary>İlan kartları için büyük kapak (2x çözünürlük, yüksek DPI'da keskin kalsın).</summary>
    public static readonly Size KartKapakBoyutu = new(600, 360);

    private static readonly ConcurrentDictionary<string, Image> KartOnbellegi = new(StringComparer.OrdinalIgnoreCase);

    public static Image? OnbellektenKart(string? yol) =>
        yol is not null && KartOnbellegi.TryGetValue(yol, out var r) ? r : null;

    /// <summary>Kart kapaklarını hazırlar; açılamayan fotoğraf için önbelleğe girilmez (kart yer tutucu çizer).</summary>
    public static void KartKapaklariniHazirla(IEnumerable<string> yollar)
    {
        foreach (var yol in yollar)
        {
            if (KartOnbellegi.ContainsKey(yol)) continue;
            using var tam = Yukle(yol);
            if (tam is not null) KartOnbellegi[yol] = Kirp(tam, KartKapakBoyutu);
        }
    }

    private static readonly ConcurrentDictionary<string, Image> KapakOnbellegi = new(StringComparer.OrdinalIgnoreCase);
    private static Image? _yokResmi;

    /// <summary>Tam boy fotoğraf (detay galerisi). Açılamazsa null.</summary>
    public static Image? Yukle(string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol)) return null;
        try
        {
            using var ms = new MemoryStream(File.ReadAllBytes(yol));
            using var kaynak = Image.FromStream(ms);
            return new Bitmap(kaynak);
        }
        catch (Exception e) when (e is ArgumentException or IOException or OutOfMemoryException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Önbellekte varsa kapak küçük resmini verir; yoksa null (henüz yüklenmedi).</summary>
    public static Image? OnbellektenKapak(string? yol) =>
        yol is not null && KapakOnbellegi.TryGetValue(yol, out var r) ? r : null;

    /// <summary>Verilen yolların kapaklarını (arka planda çağrılabilir) üretip önbelleğe koyar. Açılamayanlar "yok" resmi alır.</summary>
    public static void KapaklariHazirla(IEnumerable<string> yollar)
    {
        foreach (var yol in yollar)
        {
            if (KapakOnbellegi.ContainsKey(yol)) continue;
            using var tam = Yukle(yol);
            KapakOnbellegi[yol] = tam is null ? FotografYok() : Kirp(tam, KapakBoyutu);
        }
    }

    /// <summary>Fotoğrafı hedef boyutu tam dolduracak şekilde ortadan kırpar (sahibinden tarzı kapak).</summary>
    public static Image Kirp(Image kaynak, Size hedef)
    {
        var bmp = new Bitmap(hedef.Width, hedef.Height);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var oran = Math.Max((float)hedef.Width / kaynak.Width, (float)hedef.Height / kaynak.Height);
        var w = kaynak.Width * oran;
        var h = kaynak.Height * oran;
        g.DrawImage(kaynak, (hedef.Width - w) / 2f, (hedef.Height - h) / 2f, w, h);
        return bmp;
    }

    /// <summary>Fotoğrafı olmayan ilanlar için gri yer tutucu.</summary>
    public static Image FotografYok()
    {
        if (_yokResmi is not null) return _yokResmi;
        var bmp = new Bitmap(KapakBoyutu.Width, KapakBoyutu.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Tasarim.YerTutucu);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var f = new Font("Segoe UI", 9f); // arka planda da çağrıldığı için ortak yazı önbelleği kullanılmaz
            using var b = new SolidBrush(Tasarim.YaziSoluk);
            using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Fotoğraf yok", f, b, new RectangleF(0, 0, KapakBoyutu.Width, KapakBoyutu.Height), sf);
        }
        return _yokResmi = bmp;
    }
}
