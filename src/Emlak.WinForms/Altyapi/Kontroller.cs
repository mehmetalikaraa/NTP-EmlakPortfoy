using System.Drawing.Drawing2D;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// Elle çizilen tıklanabilir öğelerin ortak atası (kalıtım): el imleci, üzerine gelme durumu, Tab ile odaklanma,
/// Enter/Boşluk ile tıklama ve klavye kullanılırken görünen odak çerçevesi.
/// </summary>
public abstract class TiklanabilirKontrol : Control
{
    protected TiklanabilirKontrol()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
    }

    protected bool Ustunde { get; private set; }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern short GetKeyState(int tus);
    private static readonly Keys[] GezinmeTuslari = { Keys.Tab, Keys.Up, Keys.Down, Keys.Left, Keys.Right };
    private bool _klavyeyleGelindi;

    /// <summary>Odak çerçevesi yalnızca öğeye Tab ya da ok tuşuyla gelindiyse çizilir (pencere açılışında ve fareyle tıklayınca görünmez).</summary>
    protected bool OdakGorunur => Focused && _klavyeyleGelindi;

    protected override void OnMouseEnter(EventArgs e) { Ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Ustunde = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e)
    {
        _klavyeyleGelindi = Array.Exists(GezinmeTuslari, t => GetKeyState((int)t) < 0);
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnClick(EventArgs e)
    {
        if (e is MouseEventArgs { Button: not MouseButtons.Left }) return;
        base.OnClick(e);
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyData is not (Keys.Enter or Keys.Space)) return;
        e.Handled = true;
        OnClick(EventArgs.Empty);
    }

    protected static void OdakCiz(Graphics g, RectangleF r, float yaricap, Color renk)
    {
        using var yol = Tasarim.Yuvarlak(r, yaricap);
        using var kalem = new Pen(renk, Tasarim.Olcek(2f));
        g.DrawPath(kalem, yol);
    }
}

/// <summary>Yuvarlak köşeli, ince kenarlıklı beyaz kart; isteğe bağlı başlıkla. İçerik Dock=Fill ile içine konur. ic: %100 ekrana göre iç boşluk.</summary>
public class KartPaneli : Panel
{
    private string _baslik;

    public KartPaneli(string baslik = "", int ic = 14)
    {
        _baslik = baslik;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Tasarim.Zemin;
        Padding = Tasarim.Olcek(new Padding(ic + 2, string.IsNullOrEmpty(baslik) ? ic + 2 : 50, ic + 2, ic + 2));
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
        using (var yol = Tasarim.Yuvarlak(r, Tasarim.Olcek(12f)))
        using (var dolgu = new SolidBrush(Tasarim.Kart))
        using (var kalem = new Pen(Tasarim.Kenar))
        {
            g.FillPath(dolgu, yol);
            g.DrawPath(kalem, yol);
        }
        if (!string.IsNullOrEmpty(_baslik))
            TextRenderer.DrawText(g, _baslik, Tasarim.Yari(11f), new Rectangle(Tasarim.Olcek(18), Tasarim.Olcek(14), Width - Tasarim.Olcek(36), Tasarim.Olcek(26)), Tasarim.Yazi, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Panelde büyük sayı gösteren özet kartı: soldaki renkli ikon dairesi, sağda etiket ve değer. Tıklanınca (ya da Enter) ilgili sayfaya gider.</summary>
public sealed class OzetKarti : TiklanabilirKontrol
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
        AccessibleName = baslik;
        Dock = DockStyle.Fill;
    }

    public string Deger
    {
        get => _deger;
        set { _deger = value; AccessibleName = $"{_baslik}: {value}"; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.Zemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
        using (var yol = Tasarim.Yuvarlak(r, Tasarim.Olcek(12f)))
        {
            using var dolgu = new SolidBrush(Tasarim.Kart);
            using var kalem = new Pen(Ustunde ? Tasarim.Birincil : Tasarim.Kenar);
            g.FillPath(dolgu, yol);
            g.DrawPath(kalem, yol);
        }
        if (OdakGorunur) OdakCiz(g, new RectangleF(2, 2, Width - 5, Height - 5), Tasarim.Olcek(11f), Tasarim.Birincil);

        var d = Math.Min(Tasarim.Olcek(54), Height - Tasarim.Olcek(32));
        var daire = new RectangleF(Tasarim.Olcek(20), (Height - d) / 2f, d, d);
        using (var b = new SolidBrush(Color.FromArgb(28, _vurgu))) g.FillEllipse(b, daire);
        Tasarim.IkonCiz(g, _glif, daire, _vurgu, d * 0.46f);

        var x = (int)daire.Right + Tasarim.Olcek(16);
        var genislik = Width - x - Tasarim.Olcek(10);
        TextRenderer.DrawText(g, _deger, Tasarim.Font(24f, FontStyle.Bold), new Rectangle(x, Height / 2 - Tasarim.Olcek(34), genislik, Tasarim.Olcek(40)), Tasarim.Yazi, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, _baslik, Tasarim.Font(10f), new Rectangle(x, Height / 2 + Tasarim.Olcek(8), genislik, Tasarim.Olcek(22)), Tasarim.YaziSoluk, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Sol menüdeki bir gezinme öğesi: ikon + metin; seçiliyken teal dolgu.</summary>
public sealed class NavOgesi : TiklanabilirKontrol
{
    private bool _secili;

    public NavOgesi(string anahtar, string metin, string glif)
    {
        Anahtar = anahtar;
        Metin = metin;
        Glif = glif;
        AccessibleName = metin;
        Height = Tasarim.Olcek(40);
    }

    public string Anahtar { get; }
    public string Metin { get; }
    public string Glif { get; }

    public bool Secili
    {
        get => _secili;
        set { _secili = value; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tasarim.MenuZemin);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int yan = Tasarim.Olcek(10), dikey = Tasarim.Olcek(1);
        var r = new Rectangle(yan, dikey, Width - 2 * yan, Height - 2 * dikey);
        if (_secili || Ustunde)
        {
            using var yol = Tasarim.Yuvarlak(r, Tasarim.Olcek(10f));
            using var b = new SolidBrush(_secili ? Tasarim.Birincil : Tasarim.MenuUzerinde);
            g.FillPath(b, yol);
        }
        if (OdakGorunur) OdakCiz(g, RectangleF.Inflate(r, -1.5f, -1.5f), Tasarim.Olcek(9f), Color.White);
        var yazi = _secili || Ustunde ? Color.White : Tasarim.MenuYazi;
        Tasarim.IkonCiz(g, Glif, new RectangleF(r.X + Tasarim.Olcek(8), r.Y, Tasarim.Olcek(30), r.Height), yazi, Tasarim.Olcek(17f));
        TextRenderer.DrawText(g, Metin, _secili ? Tasarim.Yari(10.25f) : Tasarim.Font(10.25f), new Rectangle(r.X + Tasarim.Olcek(46), r.Y, r.Width - Tasarim.Olcek(50), r.Height), yazi,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>Hap biçimli seçici (iOS segment benzeri): sekmeler ve görünüm değiştirme için. Odaktayken sol/sağ ok ile de değişir.</summary>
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
        Height = Tasarim.Olcek(40);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleRole = AccessibleRole.PageTabList;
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
        int ic = Tasarim.Olcek(4), aralik = Tasarim.Olcek(2);
        var x = ic;
        _alanlar = new Rectangle[_ogeler.Length];
        for (int i = 0; i < _ogeler.Length; i++)
        {
            var w = TextRenderer.MeasureText(_ogeler[i], Tasarim.Yari(10f), new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width + Tasarim.Olcek(34);
            _alanlar[i] = new Rectangle(x, ic, w, Height - 2 * ic);
            x += w + aralik;
        }
        Width = x + aralik;
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        // Dock yüksekliği değiştirirse (ör. Dock=Left) hapların boyu da uyar.
        if (_alanlar.Length > 0 && _alanlar[0].Height != Height - 2 * _alanlar[0].Y) OlculeriHesapla();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var i = Array.FindIndex(_alanlar, a => a.Contains(e.Location));
        if (i != _ustunde) { _ustunde = i; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _ustunde = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnChangeUICues(UICuesEventArgs e) { Invalidate(); base.OnChangeUICues(e); }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var yon = e.KeyData switch { Keys.Left => -1, Keys.Right => 1, _ => 0 };
        if (yon == 0) return;
        e.Handled = true;
        SeciliIndeks = Math.Clamp(_secili + yon, 0, _ogeler.Length - 1);
    }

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
        using (var b = new SolidBrush(Tasarim.YerTutucu))
            g.FillPath(b, yol);
        for (int i = 0; i < _alanlar.Length; i++)
        {
            var a = _alanlar[i];
            if (i == _secili)
            {
                using var yol = Tasarim.Yuvarlak(a, a.Height / 2f);
                using var b = new SolidBrush(Color.White);
                using var k = new Pen(Focused && ShowFocusCues ? Tasarim.Birincil : Tasarim.Kenar);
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
        Size = Tasarim.Olcek(new Size(38, 38));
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

/// <summary>Tek bir ilanın fotoğraflı kartı (sahibinden/Airbnb tarzı): kapak, durum rozeti, fiyat, başlık ve konum (ayrıntılar tıklayınca detay penceresinde).</summary>
public sealed class IlanKarti : Control
{
    public static readonly int Genislik = Tasarim.Olcek(290);
    public static readonly int Aralik = Tasarim.Olcek(16);
    private static readonly int Yukseklik = Tasarim.Olcek(292);
    private static readonly int FotoYuksekligi = Tasarim.Olcek(176);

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
        float kose = Tasarim.Olcek(14f);
        using var kartYolu = Tasarim.Yuvarlak(r, kose);
        using (var dolgu = new SolidBrush(Tasarim.Kart)) g.FillPath(dolgu, kartYolu);

        // Kapak fotoğrafı (üst köşeleri yuvarlak)
        var foto = new RectangleF(r.X, r.Y, r.Width, FotoYuksekligi);
        using (var fotoYolu = Tasarim.UstYuvarlak(foto, kose))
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
                Tasarim.IkonCiz(g, Tasarim.IkEv, foto, Color.FromArgb(150, 190, 186), Tasarim.Olcek(54f));
            }
            // alttan hafif karartma: rozetler her fotoğrafta okunsun
            var golge = Tasarim.Olcek(54f);
            using (var kar = new LinearGradientBrush(new RectangleF(foto.X, foto.Y, foto.Width, golge), Color.FromArgb(110, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90f))
                g.FillRectangle(kar, foto.X, foto.Y, foto.Width, golge);
            g.Clip = eski;
        }

        int kenarBosluk = Tasarim.Olcek(14), sol = Tasarim.Olcek(16), genislik = Width - 2 * sol;
        Tasarim.Rozet(g, s.Durum, new Point(kenarBosluk, kenarBosluk), Tasarim.DurumRengi(s.DurumDeger), Color.White);
        Tasarim.Rozet(g, s.Tur, new Point(Width - Tasarim.RozetBoyutu(s.Tur).Width - kenarBosluk, kenarBosluk), Color.FromArgb(225, 255, 255, 255), Tasarim.BirincilKoyu);

        // Fiyat
        var fiyat = s.Fiyat.ToString("#,##0", Bicimlendirici.Tr) + " TL" + (s.Tur == "Kiralık" ? " / ay" : "");
        TextRenderer.DrawText(g, fiyat, Tasarim.Font(15.5f, FontStyle.Bold), new Rectangle(sol, FotoYuksekligi + Tasarim.Olcek(10), genislik, Tasarim.Olcek(30)), Tasarim.Birincil, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // Başlık (en çok 2 satır)
        TextRenderer.DrawText(g, s.Baslik, Tasarim.Yari(10.5f), new Rectangle(sol, FotoYuksekligi + Tasarim.Olcek(44), genislik, Tasarim.Olcek(44)), Tasarim.Yazi,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        // Konum
        int konumY = FotoYuksekligi + Tasarim.Olcek(92), konumX = Tasarim.Olcek(34), konumBoy = Tasarim.Olcek(22);
        Tasarim.IkonCiz(g, Tasarim.IkKonum, new RectangleF(kenarBosluk, konumY, Tasarim.Olcek(20), konumBoy), Tasarim.YaziSoluk, Tasarim.Olcek(14f));
        TextRenderer.DrawText(g, $"{s.Ilce}, {s.Il}", Tasarim.Font(9.5f), new Rectangle(konumX, konumY, Width - konumX - sol, konumBoy), Tasarim.YaziSoluk,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        // Kenar: seçiliyse vurgu, üzerindeyse koyu
        using var kenar = new Pen(_secili ? Tasarim.Birincil : (_ustunde ? Tasarim.Soluk : Tasarim.Kenar), _secili ? Tasarim.Olcek(2.5f) : 1f);
        g.DrawPath(kenar, kartYolu);
    }
}

/// <summary>Kart görünümünde ilan yokken alanı dolduran ikon + metin (gridlerdeki boş durumun aynısı).</summary>
internal sealed class BosDurumPaneli : Control
{
    public BosDurumPaneli()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Margin = Padding.Empty;
    }

    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Tasarim.Zemin);
        Tasarim.BosDurumCiz(e.Graphics, ClientRectangle, Text, Tasarim.IkEv);
    }
}

/// <summary>Kaydırılabilir ilan kartı ızgarası. Tıklama seçer; çift tıklama ve sağ tık olay olarak bildirilir.</summary>
public sealed class KartListesi : FlowLayoutPanel
{
    private readonly BosDurumPaneli _bos = new();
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
        if (kartlar.Count == 0)
        {
            _bos.Size = new Size(Math.Max(1, ClientSize.Width - 2), Math.Max(Tasarim.Olcek(140), ClientSize.Height - 2));
            return;
        }
        var alan = ClientSize.Width - SystemInformation.VerticalScrollBarWidth - IlanKarti.Aralik;
        var sutun = Math.Max(1, alan / (IlanKarti.Genislik + IlanKarti.Aralik));
        var genislik = Math.Max(IlanKarti.Genislik, alan / sutun - IlanKarti.Aralik);
        SuspendLayout();
        foreach (var k in kartlar) if (k.Width != genislik) k.Width = genislik;
        ResumeLayout(true);
    }

    /// <summary>Kartı kodla seçer ve görünür yere kaydırır; ilan listede değilse (filtreyle gizli) bir şey yapmaz.</summary>
    public void Sec(int ilanId)
    {
        if (Controls.OfType<IlanKarti>().FirstOrDefault(k => k.Satir.Id == ilanId) is not { } kart) return;
        Sec(kart, bildir: false);
        ScrollControlIntoView(kart);
    }

    public void Yukle(IReadOnlyList<IlanSatiri> satirlar, Func<IlanSatiri, Image?> resimGetir, int? odakId, string bosMetin)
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
                // Fare tekerleği çalışsın diye odak alınır; kullanıcı arama kutusuna yazıyorsa odağı çalınmaz.
                kart.MouseEnter += (_, _) => { if (!Focused && !YaziliyorMu()) Focus(); };
                kart.MouseDown += (_, e) =>
                {
                    Sec(kart);
                    if (e.Button == MouseButtons.Right) KartSagTiklandi?.Invoke(satir, kart.PointToScreen(e.Location));
                };
                kart.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) KartAcildi?.Invoke(satir); };
                Controls.Add(kart);
            }
            if (satirlar.Count == 0)
            {
                _bos.Text = bosMetin;
                Controls.Add(_bos);
            }

            if (odakId is { } id && Controls.OfType<IlanKarti>().FirstOrDefault(k => k.Satir.Id == id) is { } hedef) Sec(hedef, bildir: false);
        }
        finally { ResumeLayout(true); }
        Yerlestir();
    }

    /// <summary>Odak şu an arama kutusu, fiyat gibi bir giriş alanında mı?</summary>
    private bool YaziliyorMu()
    {
        Control? odak = FindForm();
        while (odak is ContainerControl { ActiveControl: { } ic }) odak = ic;
        return odak is TextBoxBase or DevExpress.XtraEditors.BaseEdit;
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
