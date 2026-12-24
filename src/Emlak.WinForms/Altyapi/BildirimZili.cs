using System.Drawing.Drawing2D;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Altyapi;

/// <summary>Sağ üstteki zil düğmesi: okunmamış bildirim sayısını kırmızı rozetle gösterir. Tıklanınca <see cref="Tiklandi"/> olayı tetiklenir.</summary>
public sealed class BildirimZili : Control
{
    private const string ZilGlifi = "\uEA8F";
    private bool _ustunde;
    private int _sayi;

    public BildirimZili()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Size = new Size(44, 44);
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    public event EventHandler? Tiklandi;

    public int Sayi
    {
        get => _sayi;
        set { if (_sayi == value) return; _sayi = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { base.OnClick(e); Tiklandi?.Invoke(this, EventArgs.Empty); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.Zemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var daire = new RectangleF(2, 2, Width - 4, Height - 4);
        using (var b = new SolidBrush(_ustunde ? Tasarim.BirincilAcik : Color.White)) g.FillEllipse(b, daire);
        using (var k = new Pen(Tasarim.Kenar)) g.DrawEllipse(k, daire);
        Tasarim.IkonCiz(g, ZilGlifi, daire, Tasarim.Yazi, 20);

        if (_sayi <= 0) return;
        var metin = _sayi > 9 ? "9+" : _sayi.ToString();
        var rozet = new RectangleF(Width - 22, 0, 20, 18);
        using (var yol = Tasarim.Yuvarlak(rozet, 9))
        {
            using var b = new SolidBrush(Tasarim.Tehlike);
            using var k = new Pen(Tasarim.Zemin, 2f);
            g.FillPath(b, yol);
            g.DrawPath(k, yol);
        }
        TextRenderer.DrawText(g, metin, Tasarim.Font(8f, FontStyle.Bold), Rectangle.Round(rozet), Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

/// <summary>Zile tıklanınca açılan bildirim listesi (başlık + satırlar; bildirim yoksa boş durum metni).</summary>
public sealed class BildirimListesiPaneli : Panel
{
    private const int Genislik = 400;
    private const int SatirYuksekligi = 66;
    private const int BaslikYuksekligi = 48;
    private const int AzamiYukseklik = 460;

    public BildirimListesiPaneli(IReadOnlyList<Bildirim> bildirimler, Func<Bildirim, bool> okunmamis)
    {
        BackColor = Color.White;
        var yukseklik = bildirimler.Count == 0
            ? BaslikYuksekligi + 90
            : Math.Min(AzamiYukseklik, BaslikYuksekligi + bildirimler.Count * SatirYuksekligi);
        Size = new Size(Genislik, yukseklik);

        var baslik = new Label
        {
            Text = "Bildirimler",
            Dock = DockStyle.Top,
            Height = BaslikYuksekligi,
            Padding = new Padding(18, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Tasarim.Yari(11.5f),
            ForeColor = Tasarim.Yazi,
            BackColor = Color.White
        };

        var liste = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
        if (bildirimler.Count == 0)
        {
            liste.Controls.Add(new Label
            {
                Text = "Şu an yeni bildirim yok.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = Tasarim.Font(10f),
                ForeColor = Tasarim.YaziSoluk,
                BackColor = Color.White
            });
        }
        else
        {
            // Dock=Top: son eklenen en üstte durur; bu yüzden ters sırayla eklenir.
            foreach (var b in Enumerable.Reverse(bildirimler))
                liste.Controls.Add(new BildirimSatiri(b, okunmamis(b)) { Dock = DockStyle.Top, Height = SatirYuksekligi });
        }

        Controls.Add(liste);
        Controls.Add(baslik);
        Paint += (_, e) =>
        {
            using var k = new Pen(Tasarim.Kenar);
            e.Graphics.DrawRectangle(k, 0, 0, Width - 1, Height - 1);
            e.Graphics.DrawLine(k, 0, BaslikYuksekligi - 1, Width, BaslikYuksekligi - 1);
        };
    }
}

/// <summary>Listedeki tek bildirim: türüne göre renkli ikon dairesi, başlık ve açıklama; okunmamışsa solda teal şerit.</summary>
internal sealed class BildirimSatiri : Control
{
    private readonly Bildirim _bildirim;
    private readonly bool _yeni;
    private bool _ustunde;

    public BildirimSatiri(Bildirim bildirim, bool yeni)
    {
        _bildirim = bildirim;
        _yeni = yeni;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_ustunde ? Tasarim.Zemin : (_yeni ? Color.FromArgb(240, 250, 249) : Color.White));
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var (glif, renk) = _bildirim.Tur switch
        {
            BildirimTuru.Randevu => (Tasarim.IkTakvim, Tasarim.Mor),
            BildirimTuru.Talep => (Tasarim.IkSaat, Tasarim.Turuncu),
            BildirimTuru.Arama => (Tasarim.IkTelefon, Tasarim.Yesil),
            _ => (Tasarim.IkGrafik, Tasarim.Mavi)
        };

        if (_yeni) using (var b = new SolidBrush(Tasarim.Birincil)) g.FillRectangle(b, 0, 0, 4, Height);
        var daire = new RectangleF(18, (Height - 38) / 2f, 38, 38);
        using (var b = new SolidBrush(Color.FromArgb(28, renk))) g.FillEllipse(b, daire);
        Tasarim.IkonCiz(g, glif, daire, renk, 17);

        const int x = 68;
        TextRenderer.DrawText(g, _bildirim.Baslik, Tasarim.Yari(10f), new Rectangle(x, 10, Width - x - 14, 22), Tasarim.Yazi,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, _bildirim.Aciklama, Tasarim.Font(9f), new Rectangle(x, 33, Width - x - 14, 22), Tasarim.YaziSoluk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        using var k = new Pen(Tasarim.Kenar);
        g.DrawLine(k, x, Height - 1, Width, Height - 1);
    }
}
