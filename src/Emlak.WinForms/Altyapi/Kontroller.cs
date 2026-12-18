using System.Drawing.Drawing2D;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Altyapi;

/// <summary>Yuvarlak köşeli, ince kenarlıklı beyaz kart; isteğe bağlı başlıkla. İçerik Dock=Fill ile içine konur.</summary>
public class KartPaneli : Panel
{
    private string _baslik;

    public KartPaneli(string baslik = "", int ic = 14)
    {
        _baslik = baslik;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Tasarim.Zemin;
        Padding = new Padding(ic + 2, string.IsNullOrEmpty(baslik) ? ic + 2 : 50, ic + 2, ic + 2);
    }

    public string Baslik
    {
        get => _baslik;
        set { _baslik = value; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.Zemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        using (var yol = Tasarim.Yuvarlak(r, 12))
        using (var dolgu = new SolidBrush(Tasarim.Kart))
        using (var kalem = new Pen(Tasarim.Kenar))
        {
            g.FillPath(dolgu, yol);
            g.DrawPath(kalem, yol);
        }
        if (!string.IsNullOrEmpty(_baslik))
            TextRenderer.DrawText(g, _baslik, Tasarim.Yari(11f), new Rectangle(18, 14, Width - 36, 26), Tasarim.Yazi, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Panelde büyük sayı gösteren özet kartı: soldaki renkli ikon dairesi, sağda etiket ve değer.</summary>
public sealed class OzetKarti : Control
{
    private readonly string _baslik;
    private readonly string _glif;
    private readonly Color _vurgu;
    private string _deger = "–";

    public OzetKarti(string baslik, string glif, Color vurgu)
    {
        _baslik = baslik;
        _glif = glif;
        _vurgu = vurgu;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Fill;
    }

    public string Deger
    {
        get => _deger;
        set { _deger = value; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.Zemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        using (var yol = Tasarim.Yuvarlak(r, 12))
        {
            using var dolgu = new SolidBrush(Tasarim.Kart);
            using var kalem = new Pen(Tasarim.Kenar);
            g.FillPath(dolgu, yol);
            g.DrawPath(kalem, yol);
        }

        var d = Math.Min(54, Height - 32);
        var daire = new RectangleF(20, (Height - d) / 2f, d, d);
        using (var b = new SolidBrush(Color.FromArgb(28, _vurgu))) g.FillEllipse(b, daire);
        Tasarim.IkonCiz(g, _glif, daire, _vurgu, d * 0.46f);

        var x = (int)daire.Right + 16;
        TextRenderer.DrawText(g, _deger, Tasarim.Font(24f, FontStyle.Bold), new Rectangle(x, Height / 2 - 34, Width - x - 10, 40), Tasarim.Yazi, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, _baslik, Tasarim.Font(10f), new Rectangle(x, Height / 2 + 8, Width - x - 10, 22), Tasarim.YaziSoluk, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Sol menüdeki bir gezinme öğesi: ikon + metin; seçiliyken teal dolgu.</summary>
public sealed class NavOgesi : Control
{
    private bool _ustunde;
    private bool _secili;

    public NavOgesi(string anahtar, string metin, string glif)
    {
        Anahtar = anahtar;
        Metin = metin;
        Glif = glif;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 44;
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    public string Anahtar { get; }
    public string Metin { get; }
    public string Glif { get; }

    public bool Secili
    {
        get => _secili;
        set { _secili = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.MenuZemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(10, 2, Width - 20, Height - 4);
        if (_secili || _ustunde)
        {
            using var yol = Tasarim.Yuvarlak(r, 10);
            using var b = new SolidBrush(_secili ? Tasarim.Birincil : Tasarim.MenuUzerinde);
            g.FillPath(b, yol);
        }
        var yazi = _secili ? Color.White : (_ustunde ? Color.White : Tasarim.MenuYazi);
        Tasarim.IkonCiz(g, Glif, new RectangleF(r.X + 8, r.Y, 30, r.Height), yazi, 17);
        TextRenderer.DrawText(g, Metin, _secili ? Tasarim.Yari(10.25f) : Tasarim.Font(10.25f), new Rectangle((int)r.X + 46, (int)r.Y, (int)r.Width - 50, (int)r.Height), yazi,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Hap biçimli seçici (iOS segment benzeri): sekmeler ve görünüm değiştirme için.</summary>
public sealed class SegmentSecici : Control
{
    private string[] _ogeler;
    private int _secili;
    private int _ustunde = -1;
    private Rectangle[] _alanlar = Array.Empty<Rectangle>();

    public event EventHandler? SeciliDegisti;

    public SegmentSecici(params string[] ogeler)
    {
        _ogeler = ogeler;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 40;
        Cursor = Cursors.Hand;
        OlculeriHesapla();
    }

    public int SeciliIndeks
    {
        get => _secili;
        set
        {
            if (value == _secili) return;
            _secili = value;
            Invalidate();
            SeciliDegisti?.Invoke(this, EventArgs.Empty);
        }
    }

    public void MetinAyarla(int indeks, string metin)
    {
        if (_ogeler[indeks] == metin) return;
        _ogeler[indeks] = metin;
        OlculeriHesapla();
        Invalidate();
    }

    private void OlculeriHesapla()
    {
        var x = 4;
        _alanlar = new Rectangle[_ogeler.Length];
        for (int i = 0; i < _ogeler.Length; i++)
        {
            var w = TextRenderer.MeasureText(_ogeler[i], Tasarim.Yari(10f), new Size(500, 30), TextFormatFlags.NoPadding).Width + 34;
            _alanlar[i] = new Rectangle(x, 4, w, Height - 8);
            x += w + 2;
        }
        Width = x + 2;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var i = Array.FindIndex(_alanlar, a => a.Contains(e.Location));
        if (i != _ustunde) { _ustunde = i; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _ustunde = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        var i = Array.FindIndex(_alanlar, a => a.Contains(e.Location));
        if (i >= 0) SeciliIndeks = i;
        base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.Zemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = Tasarim.Yuvarlak(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), (Height - 2) / 2f))
        using (var b = new SolidBrush(Color.FromArgb(232, 237, 242)))
            g.FillPath(b, yol);
        for (int i = 0; i < _alanlar.Length; i++)
        {
            var a = _alanlar[i];
            if (i == _secili)
            {
                using var yol = Tasarim.Yuvarlak(a, a.Height / 2f);
                using var b = new SolidBrush(Color.White);
                using var k = new Pen(Tasarim.Kenar);
                g.FillPath(b, yol);
                g.DrawPath(k, yol);
            }
            var renk = i == _secili ? Tasarim.Birincil : (i == _ustunde ? Tasarim.Yazi : Tasarim.YaziSoluk);
            TextRenderer.DrawText(g, _ogeler[i], Tasarim.Yari(10f), a, renk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}

/// <summary>Emlakçı adı baş harfleriyle yuvarlak avatar çizen küçük kontrol.</summary>
public sealed class Avatar : Control
{
    public Avatar(string ad)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Ad = ad;
        Size = new Size(38, 38);
    }

    public string Ad { get; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.MenuZemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var b = new SolidBrush(Tasarim.Birincil)) g.FillEllipse(b, 0, 0, Width - 1, Height - 1);
        var harfler = string.Concat(Ad.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0], System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))));
        TextRenderer.DrawText(g, harfler, Tasarim.Yari(10f), new Rectangle(0, 0, Width, Height), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

/// <summary>Tek bir ilanın fotoğraflı kartı (sahibinden/Airbnb tarzı): kapak, durum rozeti, fiyat, başlık, konum ve özet bilgiler.</summary>
public sealed class IlanKarti : Control
{
    public const int Genislik = 290;
    public const int Aralik = 16;
    public const int Yukseklik = 340;
    private const int FotoYuksekligi = 176;

    private readonly Func<Image?> _resim;
    private bool _ustunde;
    private bool _secili;
    private Rectangle _sahipAlani;

    public event Action<IlanSatiri>? SahipTiklandi;

    public IlanKarti(IlanSatiri satir, Func<Image?> resim)
    {
        Satir = satir;
        _resim = resim;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(Genislik, Yukseklik);
        Margin = new Padding(0, 0, Aralik, Aralik);
        Cursor = Cursors.Hand;
    }

    public IlanSatiri Satir { get; }

    public bool Secili
    {
        get => _secili;
        set { _secili = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _sahipAlani.Contains(e.Location)) { SahipTiklandi?.Invoke(Satir); return; }
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.Zemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        var s = Satir;

        var r = new RectangleF(1, 1, Width - 3, Height - 3);
        using var kartYolu = Tasarim.Yuvarlak(r, 14);
        using (var dolgu = new SolidBrush(Tasarim.Kart)) g.FillPath(dolgu, kartYolu);

        // Kapak fotoğrafı (üst köşeleri yuvarlak)
        var foto = new RectangleF(r.X, r.Y, r.Width, FotoYuksekligi);
        using (var fotoYolu = Tasarim.UstYuvarlak(foto, 14))
        {
            var eski = g.Clip;
            g.SetClip(fotoYolu, CombineMode.Intersect);
            var resim = _resim();
            if (resim is not null)
            {
                // "cover" kırpma: oranı bozmadan alanı doldur
                var oran = Math.Max(foto.Width / resim.Width, foto.Height / resim.Height);
                var kw = foto.Width / oran;
                var kh = foto.Height / oran;
                var kaynak = new RectangleF((resim.Width - kw) / 2f, (resim.Height - kh) / 2f, kw, kh);
                g.DrawImage(resim, foto, kaynak, GraphicsUnit.Pixel);
            }
            else
            {
                using var gec = new LinearGradientBrush(foto, Color.FromArgb(214, 236, 233), Color.FromArgb(236, 244, 246), 90f);
                g.FillRectangle(gec, foto);
                Tasarim.IkonCiz(g, Tasarim.IkEv, foto, Color.FromArgb(150, 190, 186), 54);
            }
            // alttan hafif karartma: rozetler her fotoğrafta okunsun
            using (var kar = new LinearGradientBrush(new RectangleF(foto.X, foto.Y, foto.Width, 54), Color.FromArgb(110, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
                g.FillRectangle(kar, foto.X, foto.Y, foto.Width, 54);
            g.Clip = eski;
        }

        Tasarim.Rozet(g, s.Durum, new Point(14, 14), Tasarim.DurumRengi(s.DurumDeger), Color.White);
        var turMetni = s.Tur;
        var turGenislik = TextRenderer.MeasureText(turMetni, Tasarim.Font(8.5f, FontStyle.Bold), new Size(300, 30), TextFormatFlags.NoPadding).Width + 18;
        Tasarim.Rozet(g, turMetni, new Point(Width - turGenislik - 14, 14), Color.FromArgb(225, 255, 255, 255), Tasarim.BirincilKoyu);

        // Fiyat
        var fiyat = s.Fiyat.ToString("#,##0", Bicimlendirici.Tr) + " TL" + (s.Tur == "Kiralık" ? " / ay" : "");
        TextRenderer.DrawText(g, fiyat, Tasarim.Font(15.5f, FontStyle.Bold), new Rectangle(16, FotoYuksekligi + 10, Width - 32, 30), Tasarim.Birincil, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Başlık (en çok 2 satır)
        TextRenderer.DrawText(g, s.Baslik, Tasarim.Yari(10.5f), new Rectangle(16, FotoYuksekligi + 44, Width - 32, 44), Tasarim.Yazi,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        // Konum
        var konumY = FotoYuksekligi + 92;
        Tasarim.IkonCiz(g, Tasarim.IkKonum, new RectangleF(14, konumY, 20, 22), Tasarim.YaziSoluk, 14);
        TextRenderer.DrawText(g, $"{s.Ilce}, {s.Il}", Tasarim.Font(9.5f), new Rectangle(34, konumY, Width - 50, 22), Tasarim.YaziSoluk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        // Ayraç + özet satırı
        var ayrac = Height - 46;
        using (var k = new Pen(Tasarim.Kenar)) g.DrawLine(k, 16, ayrac, Width - 17, ayrac);
        var ozet = new List<string>();
        if (s.M2 is { } m2) ozet.Add($"{m2} m²");
        if (s.OdaSayisi is { Length: > 0 } oda && oda != "-") ozet.Add(oda);
        ozet.Add(s.Olusturma.ToString("dd MMM yyyy", Bicimlendirici.Tr));
        TextRenderer.DrawText(g, string.Join("   ·   ", ozet), Tasarim.Font(9f), new Rectangle(16, ayrac + 1, Width - 140, 44), Tasarim.YaziSoluk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        var goz = new Rectangle(Width - 112, ayrac + 1, 52, 44);
        TextRenderer.DrawText(g, s.Goruntulenme.ToString(), Tasarim.Font(9f), new Rectangle(goz.X + 16, goz.Y, goz.Width - 16, goz.Height), Tasarim.YaziSoluk, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        Tasarim.IkonCiz(g, Tasarim.IkGoz, new RectangleF(goz.X - 2, goz.Y, 22, goz.Height), Tasarim.YaziSoluk, 14);

        // Ev sahibi düğmesi (sağ alt): tıklayınca ev sahibi bilgileri açılır
        _sahipAlani = new Rectangle(Width - 46, Height - 40, 30, 30);
        using (var b = new SolidBrush(Tasarim.BirincilAcik)) g.FillEllipse(b, _sahipAlani);
        Tasarim.IkonCiz(g, Tasarim.IkKisi, _sahipAlani, Tasarim.BirincilKoyu, 16);

        // Kenar: seçiliyse vurgu, üzerindeyse koyu
        using var kenar = new Pen(_secili ? Tasarim.Birincil : (_ustunde ? Color.FromArgb(148, 163, 184) : Tasarim.Kenar), _secili ? 2.5f : 1f);
        g.DrawPath(kenar, kartYolu);
    }
}

/// <summary>Kaydırılabilir ilan kartı ızgarası. Tıklama seçer; çift tıklama ve sağ tık olay olarak bildirilir.</summary>
public sealed class KartListesi : FlowLayoutPanel
{
    private readonly Label _bos;
    private IlanKarti? _seciliKart;

    public event EventHandler? SeciliDegisti;
    public event Action<IlanSatiri>? KartAcildi;
    public event Action<IlanSatiri, Point>? KartSagTiklandi;
    public event Action<IlanSatiri>? SahipTiklandi;

    public KartListesi()
    {
        AutoScroll = true;
        WrapContents = true;
        FlowDirection = FlowDirection.LeftToRight;
        BackColor = Tasarim.Zemin;
        Padding = new Padding(0, 0, 0, 0);
        DoubleBuffered = true;
        _bos = new Label
        {
            Text = "Bu sekmede filtrelere uyan ilan yok.",
            AutoSize = false,
            Size = new Size(600, 80),
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Tasarim.YaziSoluk,
            Font = Tasarim.Font(11f),
            Margin = new Padding(8, 24, 0, 0)
        };
    }

    public IlanSatiri? Secili => _seciliKart?.Satir;

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        Yerlestir();
    }

    /// <summary>Kartları satırı tam dolduracak şekilde genişletir (en az 290 px; sağda boşluk kalmaz).</summary>
    private void Yerlestir()
    {
        var kartlar = Controls.OfType<IlanKarti>().ToList();
        if (kartlar.Count == 0) return;
        var alan = ClientSize.Width - SystemInformation.VerticalScrollBarWidth - IlanKarti.Aralik;
        var sutun = Math.Max(1, alan / (IlanKarti.Genislik + IlanKarti.Aralik));
        var genislik = Math.Max(IlanKarti.Genislik, alan / sutun - IlanKarti.Aralik);
        SuspendLayout();
        foreach (var k in kartlar) if (k.Width != genislik) k.Width = genislik;
        ResumeLayout(true);
    }

    public void Yukle(IReadOnlyList<IlanSatiri> satirlar, Func<IlanSatiri, Image?> resimGetir, int? odakId)
    {
        SuspendLayout();
        try
        {
            var eskiler = Controls.OfType<IlanKarti>().ToList();
            Controls.Clear();
            foreach (var k in eskiler) k.Dispose();
            _seciliKart = null;

            foreach (var s in satirlar)
            {
                var satir = s;
                var kart = new IlanKarti(satir, () => resimGetir(satir));
                kart.SahipTiklandi += s => SahipTiklandi?.Invoke(s);
                kart.MouseEnter += (_, _) => { if (!Focused) Focus(); };
                kart.MouseDown += (_, e) =>
                {
                    Sec(kart);
                    if (e.Button == MouseButtons.Right) KartSagTiklandi?.Invoke(satir, kart.PointToScreen(e.Location));
                };
                kart.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) KartAcildi?.Invoke(satir); };
                Controls.Add(kart);
            }
            if (satirlar.Count == 0) Controls.Add(_bos);

            if (odakId is { } id && Controls.OfType<IlanKarti>().FirstOrDefault(k => k.Satir.Id == id) is { } hedef) Sec(hedef, bildir: false);
        }
        finally { ResumeLayout(true); }
        Yerlestir();
    }

    private void Sec(IlanKarti kart, bool bildir = true)
    {
        if (ReferenceEquals(_seciliKart, kart)) return;
        if (_seciliKart is not null) _seciliKart.Secili = false;
        _seciliKart = kart;
        kart.Secili = true;
        if (bildir) SeciliDegisti?.Invoke(this, EventArgs.Empty);
    }
}
