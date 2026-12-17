using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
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
    private readonly XtraTabControl _sekmeler = new() { Dock = DockStyle.Top, Height = 30 };
    private readonly LabelControl _sonucSayisi = new() { AutoSizeMode = LabelAutoSizeMode.Default, Margin = new Padding(16, 10, 0, 0) };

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

    public IlanlarModulu(UygulamaBaglami baglam) : base(baglam, "İlanlarım")
    {
        _grid = UiYardimcisi.GridOlustur(out _view);
        GridiKur();

        foreach (var (metin, sekme) in new[] { ("Aktif", Sekme.Aktif), ("Satıldı / Kiralandı", Sekme.SatildiKiralandi), ("Pasif", Sekme.Pasif), ("Tümü", Sekme.Tumu) })
            _sekmeler.TabPages.Add(new XtraTabPage { Text = metin, Tag = sekme });
        _sekmeler.SelectedPageChanged += (_, _) => FiltreUygula();

        var arac = UiYardimcisi.AracCubugu(
            ("Yeni ilan", YeniAsync),
            ("Detay", DetayAsync),
            ("Düzenle", DuzenleAsync),
            ("Fotoğraflar", FotograflarAsync),
            ("Durum değiştir ▾", DurumMenusuAsync),
            ("İlan linkini kopyala", LinkKopyalaAsync),
            ("Sil", SilAsync),
            ("Yenile", YenileAsync));
        UiYardimcisi.AkisPaneli(arac).Controls.Add(_sonucSayisi);

        var orta = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        orta.Controls.Add(_grid);
        orta.Controls.Add(_sekmeler);
        _grid.BringToFront();

        IcerikAlani.Controls.Add(orta);
        IcerikAlani.Controls.Add(FiltrePaneliOlustur());
        IcerikAlani.Controls.Add(arac);
        orta.BringToFront();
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

    private PanelControl FiltrePaneliOlustur()
    {
        var panel = new PanelControl { Dock = DockStyle.Left, Width = 230, Padding = new Padding(10, 6, 10, 6) };
        var akis = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Color.Transparent
        };
        const int genislik = 200;

        var baslik = new LabelControl { Text = "Filtreler", Margin = new Padding(0, 4, 0, 8) };
        baslik.Appearance.Font = new Font(baslik.Appearance.Font.FontFamily, 11f, FontStyle.Bold);
        akis.Controls.Add(baslik);

        void Alan(string etiket, Control kontrol)
        {
            akis.Controls.Add(new LabelControl { Text = etiket, Margin = new Padding(0, 6, 0, 2) });
            kontrol.Width = genislik;
            kontrol.Margin = new Padding(0, 0, 0, 2);
            akis.Controls.Add(kontrol);
        }

        _ara.Properties.NullValuePrompt = "Başlık, mahalle…";
        Alan("Ara", _ara);
        Alan("İl", _il);
        Alan("İlçe", _ilce);
        _minFiyat.Properties.NullValuePrompt = "En az (TL)";
        _maxFiyat.Properties.NullValuePrompt = "En çok (TL)";
        Alan("Fiyat aralığı", _minFiyat);
        _maxFiyat.Width = genislik;
        _maxFiyat.Margin = new Padding(0, 4, 0, 2);
        akis.Controls.Add(_maxFiyat);
        Alan("Oda sayısı", _oda);
        Alan("Satılık / Kiralık", _tur);
        Alan("Emlak tipi", _tip);

        var temizle = UiYardimcisi.Dugme("Filtreleri temizle", () => { FiltreleriTemizle(); return Task.CompletedTask; }, genislik);
        temizle.Margin = new Padding(0, 14, 0, 0);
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
        return panel;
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

    private Sekme SeciliSekme => _sekmeler.SelectedTabPage?.Tag is Sekme s ? s : Sekme.Aktif;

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

        foreach (XtraTabPage p in _sekmeler.TabPages)
        {
            var s = (Sekme)p.Tag!;
            var ad = s switch { Sekme.Aktif => "Aktif", Sekme.SatildiKiralandi => "Satıldı / Kiralandı", Sekme.Pasif => "Pasif", _ => "Tümü" };
            p.Text = $"{ad} ({uyanlar.Count(i => SekmeyeUyar(i, s))})";
        }

        var gosterilen = uyanlar.Where(i => SekmeyeUyar(i, SeciliSekme)).OrderByDescending(i => i.OlusturmaTarihi).ToList();
        _grid.DataSource = IlanSatiri.Listele(gosterilen, _sahipAdlari);
        _sonucSayisi.Text = $"{gosterilen.Count} ilan listeleniyor";
        UiYardimcisi.IdyeOdaklan(_view, odak);
    }

    // ---------------- Veri ----------------

    private IlanSatiri? Secili => UiYardimcisi.Secili<IlanSatiri>(_view);

    private IlanSatiri? SeciliyiZorunluKil()
    {
        var s = Secili;
        if (s is null) Mesajlar.Bilgi("Önce listeden bir ilan seçin.");
        return s;
    }

    protected override async Task VeriYukleAsync()
    {
        var (ilanlar, sahipler) = await Baglam.Servisler.CalistirAsync(async (k, ct) =>
        {
            // İlanlarım: yalnızca oturum açan emlakçının ilanları. Diğer emlakçıların ilanları Harita'da görünür.
            var i = await IlanYukleyici.TumunuGetirAsync(k.Ilanlar, new IlanFiltre { EmlakciId = k.AktifEmlakciId }, ct);
            var s = await k.EvSahipleri.ListeleAsync(ct);
            return (i, s);
        });
        _tumIlanlar = ilanlar;
        _sahipAdlari = sahipler.ToDictionary(x => x.Id, x => x.AdSoyad);
        _kapakYollari = ilanlar.ToDictionary(i => i.Id, i => i.Fotograflar.OrderBy(f => f.Sira).ThenBy(f => f.Id).FirstOrDefault() is { } f ? Baglam.Fotograflar.TamYol(f) : null);

        _filtreGuncelleniyor = true;
        try
        {
            SecenekleriYenile(_il, Farkli(ilanlar.Select(i => i.Il)));
            IlceleriDoldur();
        }
        finally { _filtreGuncelleniyor = false; }
        FiltreUygula();

        // Kapak küçük resimleri arka planda hazırlanır; hazır olunca liste yeniden çizilir.
        var eksik = _kapakYollari.Values.OfType<string>().Where(y => Gorseller.OnbellektenKapak(y) is null).Distinct().ToList();
        if (eksik.Count > 0)
        {
            await Task.Run(() => Gorseller.KapaklariHazirla(eksik));
            if (!IsDisposed) _grid.Invalidate(true);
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
        if (!Mesajlar.Onay($"\"{satir.Baslik}\" ilanı ve fotoğrafları silinecek. Emin misiniz?", "İlanı sil")) return;
        var basarili = await GuvenliCalistirAsync(async () =>
        {
            var dosyalar = await Baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.SilAsync(satir.Id, ct));
            Baglam.Fotograflar.DosyalariSil(dosyalar);
        });
        if (basarili) await YenileAsync();
    }

    private Task DurumMenusuAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return Task.CompletedTask;
        var menu = new ContextMenuStrip();
        foreach (var d in Etiketler.Durumlar())
        {
            var oge = new ToolStripMenuItem(d.Etiket) { Checked = d.Deger == satir.DurumDeger, Tag = d.Deger };
            oge.Click += async (_, _) => await DurumDegistirAsync(satir, d.Deger);
            menu.Items.Add(oge);
        }
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(Cursor.Position);
        return Task.CompletedTask;
    }

    private async Task DurumDegistirAsync(IlanSatiri satir, IlanDurumu durum)
    {
        if (satir.DurumDeger == durum) return;
        var basarili = await GuvenliCalistirAsync(() =>
            Baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.DurumDegistirAsync(satir.Id, durum, ct)));
        if (basarili) await YenileAsync();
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
        Oge("İlan linkini kopyala", LinkKopyalaAsync);
        menu.Items.Add(new ToolStripSeparator());
        Oge("Sil", SilAsync);
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(_grid, e.Point);
    }

    private async Task FotograflarAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        using var f = new IlanFotograflariFormu(Baglam, satir.Id, satir.Baslik);
        f.ShowDialog(FindForm());
        if (f.Degisti) await YenileAsync();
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
