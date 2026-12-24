using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Emlak.WinForms.Formlar;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Moduller;

/// <summary>
/// İlan listesi (sahibinden tarzı): üstte durum sekmeleri, solda anında çalışan filtreler, satırlarda kapak fotoğrafı.
/// Satıra tıklayınca galerili detay penceresi açılır. Tüm ilanlar bir kez okunur; sekme ve filtreler bellekte uygulanır.
/// </summary>
public sealed class IlanlarModulu : ModulKontrolu
{
    private enum Sekme { Aktif, SatildiKiralandi, Pasif, Tumu }

    private static readonly Color FiyatRengi = Color.FromArgb(176, 0, 32);
    private static readonly Color BaslikRengi = Color.FromArgb(19, 52, 112);

    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly SegmentSecici _sekmeler = new("Aktif", "Satıldı / Kiralandı", "Pasif", "Tümü");
    private readonly SegmentSecici _gorunum = new("Kartlar", "Liste");
    private readonly KartListesi _kartlar = new() { Dock = DockStyle.Fill };
    private readonly Label _sonucSayisi = new() { AutoSize = true, ForeColor = Tasarim.YaziSoluk, Font = Tasarim.Font(9.75f), Margin = new Padding(6, 12, 0, 0) };
    private KartPaneli _listeKarti = null!;

    // Filtre paneli
    private readonly TextEdit _ara = new();
    private readonly ComboBoxEdit _il = YaziKutusu();
    private readonly ComboBoxEdit _ilce = YaziKutusu();
    private readonly TextEdit _minFiyat = new();
    private readonly TextEdit _maxFiyat = new();
    private readonly ComboBoxEdit _oda = UiYardimcisi.SecenekKutusu(OdaSecenekleri());
    private readonly ComboBoxEdit _tur = UiYardimcisi.SecenekKutusu(Etiketler.TurFiltreleri());
    private readonly ComboBoxEdit _tip = UiYardimcisi.SecenekKutusu(TipFiltreleri());

    private List<Ilan> _tumIlanlar = new();
    private Dictionary<int, string> _sahipAdlari = new();
    private Dictionary<int, string?> _kapakYollari = new();
    private bool _filtreGuncelleniyor;
    private int _yuklemeSirasi; // eski yenilemenin yenisini ezmesini önler

    public IlanlarModulu(UygulamaBaglami baglam) : base(baglam, "İlanlarım")
    {
        _grid = UiYardimcisi.GridOlustur(out _view);
        GridiKur();

        _sekmeler.SeciliDegisti += (_, _) => FiltreUygula();
        _gorunum.SeciliDegisti += (_, _) => GorunumuDegistir();
        _kartlar.KartAcildi += async _ => await DetayAsync();
        _kartlar.SahipTiklandi += async satir => await SahipAcAsync(satir);
        _kartlar.KartSagTiklandi += (_, nokta) => SagTikMenusuGoster(nokta);

        var arac = UiYardimcisi.AracCubugu(
            ("Yeni ilan", YeniAsync),
            ("Detay", DetayAsync),
            ("Düzenle", DuzenleAsync),
            ("Diğer işlemler ▾", DigerMenusuAsync),
            ("Yenile", YenileAsync));
        var akis = UiYardimcisi.AkisPaneli(arac);
        akis.Controls.Add(_sonucSayisi);

        // Sekmeler ve görünüm değiştirici (Kartlar / Liste) tek satırda
        _gorunum.Margin = new Padding(0);
        _sekmeler.Dock = DockStyle.Left;
        _gorunum.Dock = DockStyle.Right;
        var sekmeSatiri = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.Transparent };
        sekmeSatiri.Controls.Add(_sekmeler);
        sekmeSatiri.Controls.Add(_gorunum);
        sekmeSatiri.Padding = new Padding(0, 0, 0, 12);

        _listeKarti = new KartPaneli(ic: 6) { Dock = DockStyle.Fill, Visible = false };
        _listeKarti.Controls.Add(_grid);
        _grid.Dock = DockStyle.Fill;

        var orta = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        orta.Controls.Add(_kartlar);
        orta.Controls.Add(_listeKarti);
        orta.Controls.Add(sekmeSatiri);
        _kartlar.BringToFront();

        IcerikAlani.Controls.Add(orta);
        IcerikAlani.Controls.Add(FiltrePaneliOlustur());
        IcerikAlani.Controls.Add(arac);
        orta.BringToFront();
        UiYardimcisi.GridGorunumuUygula(_view);
    }

    // ---------------- Grid ----------------

    private void GridiKur()
    {
        _view.OptionsView.ShowGroupPanel = false;
        _view.OptionsView.ShowAutoFilterRow = false;
        _view.OptionsView.ShowIndicator = false;
        _view.OptionsView.EnableAppearanceEvenRow = false;
        _view.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        _view.OptionsCustomization.AllowGroup = false;
        _view.OptionsCustomization.AllowColumnMoving = false;
        _view.OptionsFind.AlwaysVisible = false;
        _view.OptionsFind.AllowFindPanel = false;
        _view.RowHeight = Gorseller.KapakBoyutu.Height + 4;
        _view.Appearance.HeaderPanel.TextOptions.HAlignment = HorzAlignment.Center;
        _view.Appearance.HeaderPanel.Font = new Font(_view.Appearance.HeaderPanel.Font, FontStyle.Bold);

        UiYardimcisi.GizliIdKolonu(_view);

        var kapak = _view.Columns.AddVisible("Kapak");
        kapak.Caption = " ";
        kapak.UnboundDataType = typeof(object);
        kapak.Width = Gorseller.KapakBoyutu.Width + 4;
        kapak.MinWidth = kapak.Width;
        kapak.MaxWidth = kapak.Width;
        kapak.OptionsColumn.AllowSort = DefaultBoolean.False;
        kapak.OptionsColumn.FixedWidth = true;

        var baslik = UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Baslik), "İlan Başlığı", 360);
        Sar(baslik, HorzAlignment.Near, cokSatir: true);
        baslik.AppearanceCell.ForeColor = BaslikRengi;
        baslik.AppearanceCell.Font = new Font(_view.Appearance.Row.Font.FontFamily, 10f, FontStyle.Bold);

        Sar(UiYardimcisi.Kolon(_view, nameof(IlanSatiri.M2), "m²", 60));
        Sar(UiYardimcisi.Kolon(_view, nameof(IlanSatiri.OdaSayisi), "Oda Sayısı", 70));

        var fiyat = UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Fiyat), "Fiyat", 120);
        fiyat.DisplayFormat.FormatType = FormatType.Numeric;
        fiyat.DisplayFormat.FormatString = "#,##0 TL";
        Sar(fiyat);
        fiyat.AppearanceCell.ForeColor = FiyatRengi;
        fiyat.AppearanceCell.Font = new Font(_view.Appearance.Row.Font.FontFamily, 10f, FontStyle.Bold);

        var tarih = _view.Columns.AddVisible("TarihMetni");
        tarih.Caption = "İlan Tarihi";
        tarih.UnboundDataType = typeof(string);
        tarih.Width = 90;
        tarih.FieldNameSortGroup = nameof(IlanSatiri.Olusturma);
        Sar(tarih, cokSatir: true);

        var konum = _view.Columns.AddVisible("IlIlce");
        konum.Caption = "İl / İlçe";
        konum.UnboundDataType = typeof(string);
        konum.Width = 120;
        Sar(konum, cokSatir: true);

        var durum = UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Durum), "Durum", 90);
        durum.Width = 90;

        _view.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not IlanSatiri s) return;
            if (e.Column.FieldName == "IlIlce") e.Value = $"{s.Il}{Environment.NewLine}{s.Ilce}";
            else if (e.Column.FieldName == "TarihMetni") e.Value = s.Olusturma.ToString("dd MMMM", Bicimlendirici.Tr) + Environment.NewLine + s.Olusturma.ToString("yyyy");
        };
        _view.CustomDrawCell += (_, e) =>
        {
            if (_view.GetRow(e.RowHandle) is not IlanSatiri s) return;
            if (e.Column == kapak) { KapakCiz(e, s); e.Handled = true; }
            else if (e.Column == durum) { RozetCiz(e, s); e.Handled = true; }
        };
        _view.RowClick += async (_, e) =>
        {
            if (e.Button == MouseButtons.Left && e.Clicks == 1 && e.RowHandle >= 0) await DetayAsync();
        };
        _view.PopupMenuShowing += SagTikMenusu;
        _view.CustomDrawEmptyForeground += (_, e) =>
        {
            if (_view.RowCount > 0) return;
            e.Appearance.ForeColor = Color.Gray;
            e.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            e.Appearance.DrawString(e.Cache, "Bu sekmede filtrelere uyan ilan yok.", new Rectangle(e.Bounds.X, e.Bounds.Y + 40, e.Bounds.Width, 30));
        };
    }

    private void Sar(GridColumn c, HorzAlignment yatay = HorzAlignment.Center, bool cokSatir = false)
    {
        if (cokSatir) MemoYap(c);
        c.AppearanceCell.TextOptions.WordWrap = WordWrap.Wrap;
        c.AppearanceCell.TextOptions.VAlignment = VertAlignment.Center;
        c.AppearanceCell.TextOptions.HAlignment = yatay;
    }

    private void MemoYap(GridColumn c)
    {
        // Çok satırlı metin (il/ilçe, tarih, uzun başlık) için memo düzenleyici; grid düz hücrede satır sonunu göstermez.
        var memo = new DevExpress.XtraEditors.Repository.RepositoryItemMemoEdit { WordWrap = true };
        _grid.RepositoryItems.Add(memo);
        c.ColumnEdit = memo;
    }

    private void KapakCiz(DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e, IlanSatiri s)
    {
        e.Cache.FillRectangle(Color.White, e.Bounds);
        _kapakYollari.TryGetValue(s.Id, out var yol);
        var resim = yol is null ? Gorseller.FotografYok() : Gorseller.OnbellektenKapak(yol);
        var alan = new Rectangle(e.Bounds.X + 2, e.Bounds.Y + 2, Gorseller.KapakBoyutu.Width, Gorseller.KapakBoyutu.Height);
        if (resim is not null) e.Cache.DrawImage(resim, alan);
        else e.Cache.FillRectangle(Color.FromArgb(236, 239, 243), alan); // küçük resim arka planda hazırlanıyor
    }

    private static void RozetCiz(DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e, IlanSatiri s)
    {
        e.Appearance.DrawBackground(e.Cache, e.Bounds);
        var renk = s.DurumDeger switch
        {
            IlanDurumu.Aktif => Color.FromArgb(22, 128, 61),
            IlanDurumu.Satildi or IlanDurumu.Kiralandi => Color.FromArgb(29, 78, 216),
            _ => Color.FromArgb(107, 114, 128)
        };
        var r = new Rectangle(e.Bounds.X + (e.Bounds.Width - 78) / 2, e.Bounds.Y + (e.Bounds.Height - 22) / 2, 78, 22);
        e.Cache.FillRectangle(renk, r);
        var yazi = (DevExpress.Utils.AppearanceObject)e.Appearance.Clone();
        yazi.ForeColor = Color.White;
        yazi.Font = new Font(e.Appearance.Font, FontStyle.Bold);
        yazi.TextOptions.HAlignment = HorzAlignment.Center;
        yazi.TextOptions.VAlignment = VertAlignment.Center;
        yazi.DrawString(e.Cache, s.Durum, r);
    }

    // ---------------- Filtre paneli ----------------

    private Control FiltrePaneliOlustur()
    {
        var dis = new Panel { Dock = DockStyle.Left, Width = 276, BackColor = Color.Transparent, Padding = new Padding(0, 0, 16, 0) };
        var panel = new KartPaneli("Filtreler") { Dock = DockStyle.Fill };
        var akis = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent
        };
        const int genislik = 218;

        var gelismis = new List<Control>();
        bool gelismisMod = false;
        void Alan(string etiket, Control kontrol)
        {
            int once = akis.Controls.Count;
            var et = new LabelControl { Text = etiket, Margin = new Padding(0, 8, 0, 3) };
            et.Appearance.ForeColor = Tasarim.YaziSoluk;
            et.Appearance.Font = Tasarim.Yari(9.25f);
            akis.Controls.Add(et);
            kontrol.Width = genislik;
            kontrol.Margin = new Padding(0, 0, 0, 2);
            akis.Controls.Add(kontrol);
            if (gelismisMod) for (int n = once; n < akis.Controls.Count; n++) gelismis.Add(akis.Controls[n]);
        }

        _ara.Properties.NullValuePrompt = "Başlık, mahalle…";
        Alan("Ara", _ara);
        Alan("İl", _il);
        Alan("İlçe", _ilce);

        // Daha az kullanılan filtreler varsayılan olarak gizlidir.
        var daha = UiYardimcisi.Dugme("Daha fazla filtre ▾", () => Task.CompletedTask, genislik);
        daha.Margin = new Padding(0, 10, 0, 0);
        akis.Controls.Add(daha);
        gelismisMod = true;
        _minFiyat.Properties.NullValuePrompt = "En az (TL)";
        _maxFiyat.Properties.NullValuePrompt = "En çok (TL)";
        Alan("Fiyat aralığı", _minFiyat);
        _maxFiyat.Width = genislik;
        _maxFiyat.Margin = new Padding(0, 4, 0, 2);
        akis.Controls.Add(_maxFiyat);
        gelismis.Add(_maxFiyat);
        Alan("Oda sayısı", _oda);
        Alan("Satılık / Kiralık", _tur);
        Alan("Emlak tipi", _tip);
        gelismisMod = false;
        foreach (var c in gelismis) c.Visible = false;
        daha.Click += (_, _) =>
        {
            bool goster = !gelismis[0].Visible;
            foreach (var c in gelismis) c.Visible = goster;
            daha.Text = goster ? "Daha az filtre ▴" : "Daha fazla filtre ▾";
        };

        var temizle = UiYardimcisi.Dugme("Filtreleri temizle", () => { FiltreleriTemizle(); return Task.CompletedTask; }, genislik);
        temizle.Margin = new Padding(0, 18, 0, 0);
        temizle.AppearanceHovered.BackColor = Color.FromArgb(204, 232, 228);
        foreach (var a in new[] { temizle.Appearance, temizle.AppearancePressed }) a.BackColor = Tasarim.BirincilAcik;
        foreach (var a in new[] { temizle.Appearance, temizle.AppearanceHovered, temizle.AppearancePressed }) a.ForeColor = Tasarim.BirincilKoyu;
        akis.Controls.Add(temizle);

        _ara.EditValueChanged += (_, _) => FiltreUygula();
        _il.SelectedIndexChanged += (_, _) => { IlceleriDoldur(); FiltreUygula(); };
        _ilce.SelectedIndexChanged += (_, _) => FiltreUygula();
        _minFiyat.EditValueChanged += (_, _) => FiltreUygula();
        _maxFiyat.EditValueChanged += (_, _) => FiltreUygula();
        _oda.SelectedIndexChanged += (_, _) => FiltreUygula();
        _tur.SelectedIndexChanged += (_, _) => FiltreUygula();
        _tip.SelectedIndexChanged += (_, _) => FiltreUygula();

        panel.Controls.Add(akis);
        dis.Controls.Add(panel);
        return dis;
    }

    private static ComboBoxEdit YaziKutusu()
    {
        var k = new ComboBoxEdit();
        k.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
        k.Properties.Items.Add(Hepsi);
        k.SelectedIndex = 0;
        return k;
    }

    private const string Hepsi = "Hepsi";

    private static List<Secenek<int?>> OdaSecenekleri()
    {
        var l = new List<Secenek<int?>> { new(Hepsi, null) };
        for (int i = 1; i <= 5; i++) l.Add(new Secenek<int?>($"{i}+ oda ve üzeri", i));
        return l;
    }

    private static List<Secenek<IlanTipi?>> TipFiltreleri()
    {
        var l = new List<Secenek<IlanTipi?>> { new(Hepsi, null) };
        l.AddRange(Enum.GetValues<IlanTipi>().Select(t => new Secenek<IlanTipi?>(Etiketler.Tip(t), t)));
        return l;
    }

    private void FiltreleriTemizle()
    {
        _filtreGuncelleniyor = true;
        try
        {
            _ara.Text = "";
            _il.SelectedIndex = 0;
            IlceleriDoldur();
            _minFiyat.Text = "";
            _maxFiyat.Text = "";
            _oda.SelectedIndex = 0;
            _tur.SelectedIndex = 0;
            _tip.SelectedIndex = 0;
        }
        finally { _filtreGuncelleniyor = false; }
        FiltreUygula();
    }

    private static void SecenekleriYenile(ComboBoxEdit kutu, IEnumerable<string> degerler)
    {
        var secili = kutu.SelectedItem as string;
        kutu.Properties.Items.BeginUpdate();
        try
        {
            kutu.Properties.Items.Clear();
            kutu.Properties.Items.Add(Hepsi);
            foreach (var d in degerler) kutu.Properties.Items.Add(d);
        }
        finally { kutu.Properties.Items.EndUpdate(); }
        var i = secili is null ? 0 : kutu.Properties.Items.IndexOf(secili);
        kutu.SelectedIndex = i < 0 ? 0 : i;
    }

    private static IEnumerable<string> Farkli(IEnumerable<string> s) =>
        s.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(x => x, StringComparer.Create(Bicimlendirici.Tr, true));

    private void IlceleriDoldur()
    {
        var il = SeciliMetin(_il);
        var kaynak = il is null ? _tumIlanlar : _tumIlanlar.Where(i => Esit(i.Il, il));
        var onceki = _filtreGuncelleniyor;
        _filtreGuncelleniyor = true;
        try { SecenekleriYenile(_ilce, Farkli(kaynak.Select(i => i.Ilce))); }
        finally { _filtreGuncelleniyor = onceki; }
    }

    private static string? SeciliMetin(ComboBoxEdit k) => k.SelectedItem is string s && s != Hepsi ? s : null;

    private static bool Esit(string? a, string b) => string.Equals(a?.Trim(), b, StringComparison.CurrentCultureIgnoreCase);

    private static decimal? TutarOku(TextEdit k)
    {
        var t = k.Text.Replace(".", "").Replace(" ", "").Replace("TL", "", StringComparison.OrdinalIgnoreCase).Replace("₺", "");
        return decimal.TryParse(t, System.Globalization.NumberStyles.Number, Bicimlendirici.Tr, out var d) ? d : null;
    }

    private static int? OdaSayisi(Ilan i)
    {
        if (i.Oda is { } o) return o;
        var s = i.OdaSayisi?.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        var bas = new string(s.TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(bas, out var n) ? n : null;
    }

    private Sekme SeciliSekme => (Sekme)_sekmeler.SeciliIndeks;

    private static bool SekmeyeUyar(Ilan i, Sekme s) => s switch
    {
        Sekme.Aktif => i.Durum == IlanDurumu.Aktif,
        Sekme.SatildiKiralandi => i.Durum is IlanDurumu.Satildi or IlanDurumu.Kiralandi,
        Sekme.Pasif => i.Durum == IlanDurumu.Pasif,
        _ => true
    };

    /// <summary>Sekme dışındaki filtreler (sekme sayaçları da bunlara göre hesaplanır).</summary>
    private Func<Ilan, bool> FiltreKosulu()
    {
        var metin = _ara.Text.Trim();
        var il = SeciliMetin(_il);
        var ilce = SeciliMetin(_ilce);
        var min = TutarOku(_minFiyat);
        var max = TutarOku(_maxFiyat);
        var oda = UiYardimcisi.SecimOku<int?>(_oda);
        var tur = UiYardimcisi.SecimOku<IlanTuru?>(_tur);
        var tip = UiYardimcisi.SecimOku<IlanTipi?>(_tip);
        var tr = Bicimlendirici.Tr.CompareInfo;

        bool Icerir(string? s) => s is not null && tr.IndexOf(s, metin, System.Globalization.CompareOptions.IgnoreCase) >= 0;

        return i =>
            (metin.Length == 0 || Icerir(i.Baslik) || Icerir(i.Mahalle) || Icerir(i.Ilce) || Icerir(i.Il)) &&
            (il is null || Esit(i.Il, il)) &&
            (ilce is null || Esit(i.Ilce, ilce)) &&
            (min is null || i.Fiyat >= min) &&
            (max is null || i.Fiyat <= max) &&
            (oda is null || OdaSayisi(i) >= oda) &&
            (tur is null || i.Tur == tur) &&
            (tip is null || i.Tip == tip);
    }

    private void FiltreUygula()
    {
        if (_filtreGuncelleniyor) return;
        var odak = Secili?.Id;
        var uyanlar = _tumIlanlar.Where(FiltreKosulu()).ToList();

        foreach (var s in Enum.GetValues<Sekme>())
        {
            var ad = s switch { Sekme.Aktif => "Aktif", Sekme.SatildiKiralandi => "Satıldı / Kiralandı", Sekme.Pasif => "Pasif", _ => "Tümü" };
            _sekmeler.MetinAyarla((int)s, $"{ad}  {uyanlar.Count(i => SekmeyeUyar(i, s))}");
        }

        var gosterilen = uyanlar.Where(i => SekmeyeUyar(i, SeciliSekme)).OrderByDescending(i => i.OlusturmaTarihi).ToList();
        var satirlar = IlanSatiri.Listele(gosterilen, _sahipAdlari);
        _grid.DataSource = satirlar;
        _kartlar.Yukle(satirlar, KartResmi, odak);
        _sonucSayisi.Text = $"{gosterilen.Count} ilan listeleniyor";
        UiYardimcisi.IdyeOdaklan(_view, odak);
    }

    // ---------------- Veri ----------------

    private bool KartModu => _gorunum.SeciliIndeks == 0;

    private IlanSatiri? Secili => KartModu ? _kartlar.Secili : UiYardimcisi.Secili<IlanSatiri>(_view);

    private Image? KartResmi(IlanSatiri s) =>
        _kapakYollari.TryGetValue(s.Id, out var yol) ? Gorseller.OnbellektenKart(yol) : null;

    private void GorunumuDegistir()
    {
        _kartlar.Visible = KartModu;
        _listeKarti.Visible = !KartModu;
        if (KartModu) _kartlar.BringToFront(); else _listeKarti.BringToFront();
    }

    private IlanSatiri? SeciliyiZorunluKil()
    {
        var s = Secili;
        if (s is null) Mesajlar.Bilgi("Önce listeden bir ilan seçin.");
        return s;
    }

    protected override async Task VeriYukleAsync()
    {
        var sira = ++_yuklemeSirasi;
        bool Eskidi() => sira != _yuklemeSirasi || IsDisposed;

        var (ilanlar, sahipler) = await Baglam.Servisler.CalistirAsync(async (k, ct) =>
        {
            // İlanlarım: yalnızca oturum açan emlakçının ilanları. Diğer emlakçıların ilanları Harita'da görünür.
            var i = await IlanYukleyici.TumunuGetirAsync(k.Ilanlar, new IlanFiltre { EmlakciId = k.AktifEmlakciId }, ct);
            var s = await k.EvSahipleri.ListeleAsync(ct);
            return (i, s);
        });
        if (Eskidi()) return;
        _tumIlanlar = ilanlar;
        _sahipAdlari = sahipler.ToDictionary(x => x.Id, x => x.AdSoyad);
        // Yollar indirme yapılmadan çözülür; dosyalar aşağıda arka planda iner, o sırada kartlar yer tutucu çizer.
        var kapaklar = ilanlar.ToDictionary(i => i.Id, i => i.Fotograflar.OrderBy(f => f.Sira).ThenBy(f => f.Id).FirstOrDefault());
        _kapakYollari = kapaklar.ToDictionary(k => k.Key, k => k.Value is { } f ? Baglam.Fotograflar.YerelYol(f) : null);

        _filtreGuncelleniyor = true;
        try
        {
            SecenekleriYenile(_il, Farkli(ilanlar.Select(i => i.Il)));
            IlceleriDoldur();
        }
        finally { _filtreGuncelleniyor = false; }
        FiltreUygula();

        // Kapaklar arka planda indirilip küçültülür (veritabanı bulutta olabilir); her biri hazır oldukça liste yeniden çizilir.
        foreach (var foto in kapaklar.Values.OfType<IlanFotografi>())
        {
            var yerel = Baglam.Fotograflar.YerelYol(foto);
            if (yerel is null || (Gorseller.OnbellektenKapak(yerel) is not null && Gorseller.OnbellektenKart(yerel) is not null)) continue;
            try
            {
                await Task.Run(() =>
                {
                    if (Baglam.Fotograflar.TamYol(foto) is not { } yol) return;
                    Gorseller.KartKapaklariniHazirla(new[] { yol });
                    Gorseller.KapaklariHazirla(new[] { yol });
                });
            }
            catch (Exception) when (Eskidi()) { return; } // sayfa kapandı ya da yeniden yüklendi: eski hata gösterilmez
            if (Eskidi()) return;
            _kartlar.Invalidate(true);
            _grid.Invalidate(true);
        }
    }

    // ---------------- İşlemler ----------------

    private async Task DetayAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        using var f = new IlanDetayFormu(Baglam, satir.Id);
        f.ShowDialog(FindForm());
        if (f.Degisti) await YenileAsync();
    }

    private async Task YeniAsync()
    {
        using var f = new IlanDuzenleFormu(Baglam, new IlanDuzenlemeModeli());
        if (f.ShowDialog(FindForm()) == DialogResult.OK) await YenileAsync();
    }

    private async Task DuzenleAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        var ilan = await GuvenliGetirAsync(() => Baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.GetirAsync(satir.Id, ct)));
        if (ilan is null) { await YenileAsync(); return; }
        using var f = new IlanDuzenleFormu(Baglam, IlanDuzenlemeModeli.Ilandan(ilan));
        if (f.ShowDialog(FindForm()) == DialogResult.OK || f.FotograflarDegisti) await YenileAsync();
    }

    private async Task SilAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        var ozet = await GuvenliGetirAsync(() => Baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.RandevuOzetiAsync(satir.Id, ct)));
        if (ozet is null) return;
        var soru = $"\"{satir.Baslik}\" ilanı ve fotoğrafları silinecek. Emin misiniz?";
        if (ozet.Toplam > 0)
            soru = $"\"{satir.Baslik}\" ilanına ait {ozet.Toplam} randevu kaydı var ({ozet.Acik} tanesi açık). İlanı silerseniz bunlar ve görüşülen kişilerin bilgileri de silinir."
                 + $"{Environment.NewLine}{Environment.NewLine}Kayıtları korumak için ilanı silmek yerine durumunu \"Pasif\" yapabilirsiniz.{Environment.NewLine}{Environment.NewLine}Yine de silinsin mi?";
        if (!Mesajlar.Onay(soru, "İlanı sil")) return;
        var basarili = await GuvenliCalistirAsync(async () =>
        {
            var dosyalar = await Baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.SilAsync(satir.Id, ozet.Toplam > 0, ct));
            Baglam.Fotograflar.DosyalariSil(dosyalar);
        });
        if (basarili) await YenileAsync();
    }

    /// <summary>Az kullanılan işlemler tek menüde toplanır: araç çubuğu sade kalır.</summary>
    private Task DigerMenusuAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return Task.CompletedTask;
        var menu = new ContextMenuStrip();
        void Oge(string metin, Func<Task> eylem) => menu.Items.Add(metin, null, async (_, _) => await eylem());
        Oge("Fotoğraflar…", FotograflarAsync);
        Oge("Ev sahibi bilgileri", () => SahipAcAsync(null));
        Oge(satir.Kaynak.Tur == IlanTuru.Satilik ? "Satışı kapat…" : "Kiralamayı kapat…", () => SatisKapatAsync(satir, durumSecenegi: false));
        var durum = new ToolStripMenuItem("Durum değiştir");
        foreach (var d in Etiketler.Durumlar())
        {
            var oge = new ToolStripMenuItem(d.Etiket) { Checked = d.Deger == satir.DurumDeger };
            oge.Click += async (_, _) => await DurumDegistirAsync(satir, d.Deger);
            durum.DropDownItems.Add(oge);
        }
        menu.Items.Add(durum);
        Oge("WhatsApp ile gönder…", WhatsAppGonderAsync);
        Oge("İlan linkini kopyala", LinkKopyalaAsync);
        menu.Items.Add(new ToolStripSeparator());
        Oge("Sil", SilAsync);
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(Cursor.Position);
        return Task.CompletedTask;
    }

    /// <summary>Satış/kiralama kapatma penceresi. Yalnızca "sadece durumu değiştir" seçildiyse true (durumu çağıran değiştirir).</summary>
    private async Task<bool> SatisKapatAsync(IlanSatiri satir, bool durumSecenegi)
    {
        using var f = new SatisKapatFormu(Baglam, new SatisKapatmaModeli(satir.Kaynak), durumSecenegi);
        if (f.ShowDialog(FindForm()) != DialogResult.OK) return false;
        if (f.YalnizcaDurum) return true;
        await YenileAsync();
        return false;
    }

    private async Task DurumDegistirAsync(IlanSatiri satir, IlanDurumu durum)
    {
        if (satir.DurumDeger == durum) return;
        if (durum == KomisyonHesabi.KapanisDurumu(satir.Kaynak.Tur) && !await SatisKapatAsync(satir, durumSecenegi: true)) return;
        var degisti = false;
        await GuvenliCalistirAsync(async () =>
        {
            if (!await IlanKapatma.OnaylaAsync(Baglam, satir.Id, durum)) return;
            await Baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.DurumDegistirAsync(satir.Id, durum, ct));
            degisti = true;
        });
        if (degisti) await YenileAsync();
    }

    /// <summary>Satıra sağ tıklayınca: Detay, Düzenle, Fotoğraflar, İlan linkini kopyala, Sil.</summary>
    private void SagTikMenusu(object? sender, PopupMenuShowingEventArgs e)
    {
        if (e.MenuType != GridMenuType.Row || e.HitInfo.RowHandle < 0) return;
        _view.FocusedRowHandle = e.HitInfo.RowHandle;
        var menu = new ContextMenuStrip();
        void Oge(string metin, Func<Task> eylem) => menu.Items.Add(metin, null, async (_, _) => await eylem());
        Oge("Detay", DetayAsync);
        Oge("Düzenle", DuzenleAsync);
        Oge("Fotoğraflar…", FotograflarAsync);
        Oge("Ev sahibi bilgileri", () => SahipAcAsync(null));
        Oge("İlan linkini kopyala", LinkKopyalaAsync);
        menu.Items.Add(new ToolStripSeparator());
        Oge("Sil", SilAsync);
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(_grid, e.Point);
    }

    private void SagTikMenusuGoster(Point ekranNoktasi)
    {
        var menu = new ContextMenuStrip();
        void Oge(string metin, Func<Task> eylem) => menu.Items.Add(metin, null, async (_, _) => await eylem());
        Oge("Detay", DetayAsync);
        Oge("Düzenle", DuzenleAsync);
        Oge("Fotoğraflar…", FotograflarAsync);
        Oge("Ev sahibi bilgileri", () => SahipAcAsync(null));
        Oge("İlan linkini kopyala", LinkKopyalaAsync);
        menu.Items.Add(new ToolStripSeparator());
        Oge("Sil", SilAsync);
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(ekranNoktasi);
    }

    /// <summary>İlanın ev sahibi bilgilerini açar (kartın kişi düğmesi, araç çubuğu ve sağ tık menüsü). Satır verilmezse seçili ilan kullanılır.</summary>
    private async Task SahipAcAsync(IlanSatiri? satir)
    {
        satir ??= SeciliyiZorunluKil();
        if (satir is null) return;
        if (satir.EvSahibiId is not { } sahipId)
        {
            Mesajlar.Bilgi($"\"{satir.Baslik}\" ilanına bağlı bir ev sahibi kaydı yok.");
            return;
        }
        var sahip = await GuvenliGetirAsync(() => Baglam.Servisler.CalistirAsync((k, ct) => k.EvSahipleri.GetirAsync(sahipId, ct)));
        if (sahip is null) return;
        using var f = new EvSahibiDuzenleFormu(Baglam, EvSahibiDuzenlemeModeli.Sahipten(sahip));
        f.Text = $"Ev sahibi - {satir.Baslik}";
        if (f.ShowDialog(FindForm()) == DialogResult.OK) await YenileAsync();
    }

    private async Task FotograflarAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        using var f = new IlanFotograflariFormu(Baglam, satir.Id, satir.Baslik);
        f.ShowDialog(FindForm());
        if (f.Degisti) await YenileAsync();
    }

    private async Task WhatsAppGonderAsync()
    {
        if (SeciliyiZorunluKil() is { } satir) await WhatsAppGonderici.IlanGonderAsync(FindForm(), Baglam, satir.Kaynak);
    }

    private Task LinkKopyalaAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return Task.CompletedTask;
        try
        {
            var adres = Baglam.Tercihler.IlanAdresi(satir.Kod);
            Clipboard.SetText(adres);
            Mesajlar.Bilgi($"İlan linki panoya kopyalandı:{Environment.NewLine}{adres}");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Mesajlar.Uyari("Pano şu anda kullanılamıyor, tekrar deneyin.");
        }
        return Task.CompletedTask;
    }
}
