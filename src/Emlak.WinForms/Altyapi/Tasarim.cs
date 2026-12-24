using System.Drawing.Drawing2D;
using System.Drawing.Text;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;

namespace Emlak.WinForms.Altyapi;

/// <summary>Uygulamanın ortak görsel dili: renk paleti, yazı tipleri, ikonlar (Segoe Fluent/MDL2 glifleri) ve çizim yardımcıları.</summary>
public static class Tasarim
{
    // Mobil web panelindeki teal (#0F766E) ile aynı ana renk.
    public static readonly Color Birincil = Color.FromArgb(15, 118, 110);
    public static readonly Color BirincilKoyu = Color.FromArgb(17, 94, 89);
    public static readonly Color BirincilAcik = Color.FromArgb(224, 242, 240);
    public static readonly Color Zemin = Color.FromArgb(243, 246, 248);
    public static readonly Color Kart = Color.White;
    public static readonly Color Kenar = Color.FromArgb(226, 232, 240);
    public static readonly Color Yazi = Color.FromArgb(15, 23, 42);
    public static readonly Color YaziSoluk = Color.FromArgb(100, 116, 139);
    /// <summary>Pasif yazı, boş durum ikonu ve üzerindeyken koyulaşan kenar.</summary>
    public static readonly Color Soluk = Color.FromArgb(148, 163, 184);
    public static readonly Color Tehlike = Color.FromArgb(185, 28, 28);
    public static readonly Color Uyari = Color.FromArgb(180, 83, 9);

    public static readonly Color MenuZemin = Color.FromArgb(14, 40, 44);
    public static readonly Color MenuUzerinde = Color.FromArgb(26, 62, 66);
    public static readonly Color MenuYazi = Color.FromArgb(203, 225, 224);
    public static readonly Color MenuSoluk = Color.FromArgb(108, 146, 148);

    public static readonly Color Yesil = Color.FromArgb(22, 128, 61);
    public static readonly Color Mavi = Color.FromArgb(37, 99, 235);
    public static readonly Color Turuncu = Color.FromArgb(217, 119, 6);
    public static readonly Color Mor = Color.FromArgb(124, 58, 237);
    public static readonly Color Gri = Color.FromArgb(107, 114, 128);

    // ---------- Başlangıç ayarları ----------

    /// <summary>Uygulama açılırken (hiçbir kontrol üretilmeden önce) bir kez çağrılır.</summary>
    public static void Baslat()
    {
        WindowsFormsSettings.DefaultFont = new Font("Segoe UI", 9.75f);
        WindowsFormsSettings.DefaultMenuFont = new Font("Segoe UI", 9.75f);
        WindowsFormsSettings.AllowRoundedWindowCorners = DevExpress.Utils.DefaultBoolean.True;
    }

    /// <summary>Seçilen DevExpress teması WXI ise vurgu rengini marka tealine çeker.</summary>
    public static void VurguRengiUygula()
    {
        try
        {
            //UserLookAndFeel.Default.SkinMaskColor = Birincil;
        }
        catch (Exception)
        {
            // Bu tema renk karışımını desteklemiyorsa olduğu gibi kalır.
        }
    }

    // ---------- Ölçek ----------

    /// <summary>96 DPI'a (%100) göre yazılmış ölçüyü, kontrolün bulunduğu ekranın piksel karşılığına çevirir (%125'te 40 → 50).</summary>
    public static int Olcek(Control k, int mantiksal) => k.LogicalToDeviceUnits(mantiksal);

    public static float Olcek(Control k, float mantiksal) => mantiksal * k.DeviceDpi / 96f;

    // ---------- Yazı tipleri ----------

    private static readonly Dictionary<(float, FontStyle, string), Font> Yazilar = new();

    public static Font Font(float punto, FontStyle stil = FontStyle.Regular, string aile = "Segoe UI")
    {
        var anahtar = (punto, stil, aile);
        if (!Yazilar.TryGetValue(anahtar, out var f)) Yazilar[anahtar] = f = new Font(aile, punto, stil, GraphicsUnit.Point);
        return f;
    }

    public static Font Yari(float punto) => Font(punto, FontStyle.Regular, "Segoe UI Semibold");

    private static string? _ikonAilesi;
    private static string IkonAilesi => _ikonAilesi ??= BulIkonAilesi();

    private static string BulIkonAilesi()
    {
        using var kume = new InstalledFontCollection();
        var adlar = kume.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return adlar.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    }

    // ---------- İkonlar ----------

    public const string IkEv = "";
    public const string IkPanel = "\uF0E2";
    public const string IkHarita = "\uE909";
    public const string IkKisiler = "";
    public const string IkKisi = "";
    public const string IkTakvim = "";
    public const string IkBelge = "";
    public const string IkSohbet = "";
    public const string IkGrafik = "\uE9D2";
    public const string IkAyar = "";
    public const string IkArti = "";
    public const string IkDuzenle = "";
    public const string IkSil = "";
    public const string IkYenile = "";
    public const string IkAra = "";
    public const string IkGoz = "";
    public const string IkSaat = "";
    public const string IkKopyala = "";
    public const string IkResim = "";
    public const string IkYazdir = "";
    public const string IkTelefon = "";
    public const string IkKonum = "\uE7B7";

    /// <summary>Glifi verilen dikdörtgenin ortasına çizer (vektörel: her çözünürlükte keskin).</summary>
    public static void IkonCiz(Graphics g, string glif, RectangleF alan, Color renk, float punto)
    {
        using var f = new Font(IkonAilesi, punto, FontStyle.Regular, GraphicsUnit.Pixel);
        using var b = new SolidBrush(renk);
        using var sf = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        var eski = g.TextRenderingHint;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.DrawString(glif, f, b, alan, sf);
        g.TextRenderingHint = eski;
    }

    /// <summary>Düğme ikonu gibi küçük resimler için glifi bitmap'e çevirir.</summary>
    public static Bitmap IkonResmi(string glif, int boyut, Color renk)
    {
        var bmp = new Bitmap(boyut, boyut);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        IkonCiz(g, glif, new RectangleF(0, 0, boyut, boyut), renk, boyut * 0.85f);
        return bmp;
    }

    /// <summary>Pencere simgesi: tealli yuvarlak kare içinde beyaz ev.</summary>
    public static Icon UygulamaSimgesi()
    {
        using var bmp = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var yol = Yuvarlak(new RectangleF(2, 2, 60, 60), 16);
            using var firca = new LinearGradientBrush(new Rectangle(0, 0, 64, 64), Birincil, BirincilKoyu, 45f);
            g.FillPath(firca, yol);
            IkonCiz(g, IkEv, new RectangleF(0, 0, 64, 64), Color.White, 36);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    // ---------- Şekil yardımcıları ----------

    public static GraphicsPath Yuvarlak(RectangleF r, float yaricap)
    {
        var d = yaricap * 2;
        var yol = new GraphicsPath();
        yol.AddArc(r.X, r.Y, d, d, 180, 90);
        yol.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        yol.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        yol.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        yol.CloseFigure();
        return yol;
    }

    /// <summary>Yalnızca üst köşeleri yuvarlak şekil (kart fotoğrafı için).</summary>
    public static GraphicsPath UstYuvarlak(RectangleF r, float yaricap)
    {
        var d = yaricap * 2;
        var yol = new GraphicsPath();
        yol.AddArc(r.X, r.Y, d, d, 180, 90);
        yol.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        yol.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
        yol.CloseFigure();
        return yol;
    }

    public static void Rozet(Graphics g, string metin, Point sol, Color zemin, Color yazi, float punto = 8.5f)
    {
        using var f = Font(punto, FontStyle.Bold);
        var boyut = TextRenderer.MeasureText(g, metin, f, new Size(400, 40), TextFormatFlags.NoPadding);
        var r = new RectangleF(sol.X, sol.Y, boyut.Width + 18, boyut.Height + 8);
        using var yol = Yuvarlak(r, r.Height / 2);
        using var b = new SolidBrush(zemin);
        g.FillPath(b, yol);
        TextRenderer.DrawText(g, metin, f, Rectangle.Round(r), yazi, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    public static Color DurumRengi(Emlak.Shared.IlanDurumu d) => d switch
    {
        Emlak.Shared.IlanDurumu.Aktif => Yesil,
        Emlak.Shared.IlanDurumu.Satildi or Emlak.Shared.IlanDurumu.Kiralandi => Mavi,
        _ => Gri
    };
}
