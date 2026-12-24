using System.Drawing.Drawing2D;
using System.Drawing.Text;
using DevExpress.XtraEditors;

namespace Emlak.WinForms.Altyapi;

/// <summary>Uygulamanın ortak görsel dili: renk paleti, yazı tipleri, ikonlar (Segoe Fluent/MDL2 glifleri) ve çizim yardımcıları.</summary>
public static class Tasarim
{
    // Mobil web panelindeki teal (#0F766E) ile aynı ana renk.
    public static readonly Color Birincil = Color.FromArgb(15, 118, 110);
    public static readonly Color BirincilKoyu = Color.FromArgb(17, 94, 89);
    public static readonly Color BirincilAcik = Color.FromArgb(224, 242, 240);
    public static readonly Color BirincilBasili = Color.FromArgb(204, 232, 228);
    /// <summary>Logo geçişinin açık ucu.</summary>
    public static readonly Color BirincilParlak = Color.FromArgb(20, 160, 148);
    public static readonly Color Zemin = Color.FromArgb(243, 246, 248);
    public static readonly Color Kart = Color.White;
    public static readonly Color Kenar = Color.FromArgb(226, 232, 240);
    public static readonly Color Yazi = Color.FromArgb(15, 23, 42);
    public static readonly Color YaziSoluk = Color.FromArgb(100, 116, 139);
    /// <summary>Okunmamış bildirim satırının zemini.</summary>
    public static readonly Color YeniSatir = Color.FromArgb(240, 250, 249);
    public static readonly Color DugmeKenari = Color.FromArgb(203, 213, 225);
    /// <summary>Fotoğraf yer tutucusu, sekme zemini gibi nötr dolgular.</summary>
    public static readonly Color YerTutucu = Color.FromArgb(232, 237, 242);
    /// <summary>Pasif yazı, boş durum ikonu ve üzerindeyken koyulaşan kenar.</summary>
    public static readonly Color Soluk = Color.FromArgb(148, 163, 184);
    public static readonly Color Tehlike = Color.FromArgb(185, 28, 28);
    public static readonly Color Uyari = Color.FromArgb(180, 83, 9);

    public static readonly Color MenuZemin = Color.FromArgb(14, 40, 44);
    public static readonly Color MenuUzerinde = Color.FromArgb(26, 62, 66);
    public static readonly Color MenuYazi = Color.FromArgb(203, 225, 224);
    public static readonly Color MenuSoluk = Color.FromArgb(108, 146, 148);
    public static readonly Color MenuCizgi = Color.FromArgb(36, 72, 76);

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

    // ---------- Ölçek ----------

    // Program "sistem DPI" farkındadır (WindowsFormsSettings.SetDPIAware) ve hiçbir pencere AutoScaleMode kullanmaz:
    // punto cinsinden yazılar kendiliğinden büyür, piksel ölçüler büyümez. Bu yüzden her piksel ölçü yalnızca bir kez,
    // yazıldığı yerde Olcek ile çevrilir. Bir pencereye AutoScaleMode verilirse ölçüler iki kez büyür.
    private static float? _olcekKatsayisi;

    private static float OlcekKatsayisi
    {
        get
        {
            if (_olcekKatsayisi is { } k) return k;
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            return (_olcekKatsayisi = g.DpiX / 96f).Value;
        }
    }

    /// <summary>%100 ekrana göre yazılmış piksel ölçüyü geçerli ölçeğe çevirir (%125'te 40 → 50).</summary>
    public static int Olcek(int piksel) => (int)Math.Round(piksel * OlcekKatsayisi);

    public static float Olcek(float piksel) => piksel * OlcekKatsayisi;

    public static Size Olcek(Size s) => new(Olcek(s.Width), Olcek(s.Height));

    public static Rectangle Olcek(Rectangle r) => new(Olcek(r.X), Olcek(r.Y), Olcek(r.Width), Olcek(r.Height));

    public static Padding Olcek(Padding p) => new(Olcek(p.Left), Olcek(p.Top), Olcek(p.Right), Olcek(p.Bottom));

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
    public const string IkZil = "\uEA8F";

    /// <summary>Glifi verilen dikdörtgenin ortasına çizer (vektörel: her çözünürlükte keskin). boy ekran pikselidir; sabit değer verilirken Olcek kullanılmalı.</summary>
    public static void IkonCiz(Graphics g, string glif, RectangleF alan, Color renk, float boy)
    {
        using var f = new Font(IkonAilesi, boy, FontStyle.Regular, GraphicsUnit.Pixel);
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
        var r = new Rectangle(sol, RozetBoyutu(metin, punto));
        using var yol = Yuvarlak(r, r.Height / 2f);
        using var b = new SolidBrush(zemin);
        g.FillPath(b, yol);
        TextRenderer.DrawText(g, metin, Font(punto, FontStyle.Bold), r, yazi,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping);
    }

    /// <summary>Rozetin yazısına göre kaplayacağı alan (sağa yaslamak ya da ortalamak için).</summary>
    public static Size RozetBoyutu(string metin, float punto = 8.5f)
    {
        var boyut = TextRenderer.MeasureText(metin, Font(punto, FontStyle.Bold), new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
        return new Size(boyut.Width + Olcek(18), boyut.Height + Olcek(8));
    }

    /// <summary>Boş liste görünümü: ortada soluk ikon, altında kısa metin. Alan çok basıksa yalnızca metin çizilir.</summary>
    public static void BosDurumCiz(Graphics g, Rectangle alan, string mesaj, string? glif)
    {
        int ikonBoy = Olcek(34), bosluk = Olcek(10), metinBoy = Olcek(48), kenar = Olcek(16);
        var ikonVar = glif is not null && alan.Height >= ikonBoy + bosluk + metinBoy;
        var toplam = metinBoy + (ikonVar ? ikonBoy + bosluk : 0);
        var y = alan.Y + Math.Max(0, (alan.Height - toplam) / 2);
        if (ikonVar)
        {
            IkonCiz(g, glif!, new RectangleF(alan.X, y, alan.Width, ikonBoy), Soluk, ikonBoy * 0.9f);
            y += ikonBoy + bosluk;
        }
        using var b = new SolidBrush(YaziSoluk);
        using var bicim = new StringFormat { Alignment = StringAlignment.Center };
        g.DrawString(mesaj, Font(10.5f), b, new RectangleF(alan.X + kenar, y, Math.Max(1, alan.Width - 2 * kenar), metinBoy), bicim);
    }

    public static Color DurumRengi(Emlak.Shared.IlanDurumu d) => d switch
    {
        Emlak.Shared.IlanDurumu.Aktif => Yesil,
        Emlak.Shared.IlanDurumu.Satildi or Emlak.Shared.IlanDurumu.Kiralandi => Mavi,
        _ => Gri
    };
}
