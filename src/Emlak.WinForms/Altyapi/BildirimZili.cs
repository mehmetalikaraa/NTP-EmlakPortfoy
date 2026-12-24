using System.Drawing.Drawing2D;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Altyapi;

/// <summary>Sağ üstteki zil düğmesi: okunmamış bildirim sayısını kırmızı rozetle gösterir.</summary>
public sealed class BildirimZili : TiklanabilirKontrol
{
    private int _sayi;

    public BildirimZili()
    {
        AccessibleName = "Bildirimler";
        Size = Tasarim.Olcek(new Size(48, 44));
    }

    public int Sayi
    {
        get => _sayi;
        set { if (_sayi == value) return; _sayi = value; AccessibleName = value > 0 ? $"Bildirimler, {value} yeni" : "Bildirimler"; Invalidate(); }
    }


    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.Zemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var cap = Math.Min(Width, Height) - Tasarim.Olcek(4f);
        var daire = new RectangleF((Width - cap) / 2f, (Height - cap) / 2f, cap, cap);
        using (var b = new SolidBrush(Ustunde ? Tasarim.BirincilAcik : Color.White)) g.FillEllipse(b, daire);
        using (var k = new Pen(OdakGorunur ? Tasarim.Birincil : Tasarim.Kenar, OdakGorunur ? Tasarim.Olcek(2f) : 1f)) g.DrawEllipse(k, daire);
        Tasarim.IkonCiz(g, Tasarim.IkZil, daire, Tasarim.Yazi, Tasarim.Olcek(20f));

        if (_sayi <= 0) return;
        var metin = _sayi > 9 ? "9+" : _sayi.ToString();
        var rozet = new RectangleF(Width - Tasarim.Olcek(22f), Tasarim.Olcek(1f), Tasarim.Olcek(20f), Tasarim.Olcek(18f));
        using (var yol = Tasarim.Yuvarlak(rozet, rozet.Height / 2f))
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

/// <summary>Zile tıklanınca açılan bildirim listesi (başlık + satırlar; bildirim yoksa boş durum metni). Satıra tıklanınca <see cref="Secildi"/> tetiklenir.</summary>
public sealed class BildirimListesiPaneli : Panel
{
    private readonly Panel _liste;

    public event Action<Bildirim>? Secildi;

    public BildirimListesiPaneli(IReadOnlyList<Bildirim> bildirimler, Func<Bildirim, bool> okunmamis)
    {
        int satirYuksekligi = Tasarim.Olcek(66), baslikYuksekligi = Tasarim.Olcek(48);
        BackColor = Color.White;
        Padding = new Padding(1); // ince çerçeve çizgisine yer
        var yukseklik = bildirimler.Count == 0
            ? baslikYuksekligi + Tasarim.Olcek(130)
            : Math.Min(Tasarim.Olcek(460), baslikYuksekligi + bildirimler.Count * satirYuksekligi);
        Size = new Size(Tasarim.Olcek(400), yukseklik + 2);

        var baslik = new Label
        {
            Text = "Bildirimler",
            Dock = DockStyle.Top,
            Height = baslikYuksekligi,
            Padding = Tasarim.Olcek(new Padding(18, 0, 0, 0)),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Tasarim.Yari(11.5f),
            ForeColor = Tasarim.Yazi,
            BackColor = Color.White
        };
        baslik.Paint += (_, e) =>
        {
            using var k = new Pen(Tasarim.Kenar);
            e.Graphics.DrawLine(k, 0, baslik.Height - 1, baslik.Width, baslik.Height - 1);
        };

        _liste = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
        if (bildirimler.Count == 0)
            _liste.Paint += (_, e) => Tasarim.BosDurumCiz(e.Graphics, _liste.ClientRectangle, "Şu an yeni bildirim yok.", Tasarim.IkZil);

        // Dock=Top: son eklenen en üstte durur; bu yüzden ters sırayla eklenir (TabIndex görünen sırayı izler).
        for (int i = bildirimler.Count - 1; i >= 0; i--)
        {
            var b = bildirimler[i];
            var satir = new BildirimSatiri(b, okunmamis(b)) { Dock = DockStyle.Top, Height = satirYuksekligi, TabIndex = i };
            satir.Click += (_, _) => Secildi?.Invoke(b);
            _liste.Controls.Add(satir);
        }

        Controls.Add(_liste);
        Controls.Add(baslik);
        Paint += (_, e) =>
        {
            using var k = new Pen(Tasarim.Kenar);
            e.Graphics.DrawRectangle(k, 0, 0, Width - 1, Height - 1);
        };
    }

    /// <summary>Liste açılınca klavyeyle gezilebilsin diye en üstteki satıra odaklanır.</summary>
    public void IlkSatiraOdaklan() => _liste.Controls.OfType<BildirimSatiri>().MinBy(s => s.TabIndex)?.Focus();
}

/// <summary>Listedeki tek bildirim: türüne göre renkli ikon dairesi, başlık ve açıklama; okunmamışsa solda teal şerit.</summary>
internal sealed class BildirimSatiri : TiklanabilirKontrol
{
    private readonly Bildirim _bildirim;
    private readonly bool _yeni;

    public BildirimSatiri(Bildirim bildirim, bool yeni)
    {
        _bildirim = bildirim;
        _yeni = yeni;
        AccessibleName = $"{bildirim.Baslik}. {bildirim.Aciklama}";
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyData is not (Keys.Up or Keys.Down)) return;
        e.Handled = true;
        Parent?.SelectNextControl(this, e.KeyData == Keys.Down, tabStopOnly: true, nested: false, wrap: true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Ustunde || OdakGorunur ? Tasarim.Zemin : (_yeni ? Tasarim.YeniSatir : Color.White));
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var (glif, renk) = _bildirim.Tur switch
        {
            BildirimTuru.Randevu => (Tasarim.IkTakvim, Tasarim.Mor),
            BildirimTuru.Talep => (Tasarim.IkSaat, Tasarim.Turuncu),
            BildirimTuru.Arama => (Tasarim.IkTelefon, Tasarim.Yesil),
            _ => (Tasarim.IkGrafik, Tasarim.Mavi)
        };

        if (_yeni || OdakGorunur)
            using (var b = new SolidBrush(Tasarim.Birincil)) g.FillRectangle(b, 0, 0, Tasarim.Olcek(4), Height);
        var cap = Tasarim.Olcek(38f);
        var daire = new RectangleF(Tasarim.Olcek(18f), (Height - cap) / 2f, cap, cap);
        using (var b = new SolidBrush(Color.FromArgb(28, renk))) g.FillEllipse(b, daire);
        Tasarim.IkonCiz(g, glif, daire, renk, Tasarim.Olcek(17f));

        int x = Tasarim.Olcek(68), genislik = Width - x - Tasarim.Olcek(14), satir = Tasarim.Olcek(22);
        TextRenderer.DrawText(g, _bildirim.Baslik, Tasarim.Yari(10f), new Rectangle(x, Tasarim.Olcek(10), genislik, satir), Tasarim.Yazi,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, _bildirim.Aciklama, Tasarim.Font(9f), new Rectangle(x, Tasarim.Olcek(33), genislik, satir), Tasarim.YaziSoluk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        using var k = new Pen(Tasarim.Kenar);
        g.DrawLine(k, x, Height - 1, Width, Height - 1);
    }
}
