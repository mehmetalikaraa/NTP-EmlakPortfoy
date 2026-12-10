using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Modeller;
using DXC = DevExpress.XtraCharts;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Moduller;

/// <summary>Panel: özet kartları, 14 günlük görüntülenme grafiği, en çok ilgi gören ilanlar ve bugünkü randevular. Veri IPanelServisi'nden gelir.</summary>
public sealed class PanelModulu : ModulKontrolu
{
    private readonly OzetKarti _kartBekleyen = new("Bekleyen randevu", Color.FromArgb(217, 119, 6));
    private readonly OzetKarti _kartAktif = new("Aktif ilan", Color.FromArgb(37, 99, 235));
    private readonly OzetKarti _kartMusteri = new("Müşteri", Color.FromArgb(13, 148, 136));
    private readonly OzetKarti _kartBugun = new("Bugünkü randevu", Color.FromArgb(124, 58, 237));
    private readonly DXC.ChartControl _grafik = new() { Dock = DockStyle.Fill };
    private readonly GridControl _ilgiGrid;
    private readonly GridControl _bugunGrid;

    public PanelModulu(UygulamaBaglami baglam) : base(baglam, "Panel")
    {
        var kartlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, BackColor = Color.Transparent };
        for (int i = 0; i < 4; i++) kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        kartlar.Controls.Add(_kartBekleyen, 0, 0);
        kartlar.Controls.Add(_kartAktif, 1, 0);
        kartlar.Controls.Add(_kartMusteri, 2, 0);
        kartlar.Controls.Add(_kartBugun, 3, 0);

        _ilgiGrid = UiYardimcisi.GridOlustur(out var ilgiView);
        ilgiView.OptionsView.ShowGroupPanel = false;
        ilgiView.OptionsView.ShowAutoFilterRow = false;
        UiYardimcisi.Kolon(ilgiView, nameof(IlgiSatiri.Baslik), "İlan", 260);
        UiYardimcisi.Kolon(ilgiView, nameof(IlgiSatiri.Goruntulenme), "Görüntülenme", 90);
        UiYardimcisi.Kolon(ilgiView, nameof(IlgiSatiri.Favori), "Favori", 60);

        _bugunGrid = UiYardimcisi.GridOlustur(out var bugunView);
        bugunView.OptionsView.ShowGroupPanel = false;
        bugunView.OptionsView.ShowAutoFilterRow = false;
        UiYardimcisi.TarihKolonu(bugunView, nameof(RandevuSatiri.Baslangic), "Saat", "HH:mm", 70);
        UiYardimcisi.Kolon(bugunView, nameof(RandevuSatiri.IlanBaslik), "İlan", 260);
        UiYardimcisi.Kolon(bugunView, nameof(RandevuSatiri.TalepEden), "Kişi", 140);
        UiYardimcisi.Kolon(bugunView, nameof(RandevuSatiri.Telefon), "Telefon", 110);
        UiYardimcisi.Kolon(bugunView, nameof(RandevuSatiri.Durum), "Durum", 90);

        var grafikGrubu = Grup("Son 14 gün görüntülenme", _grafik);
        var ilgiGrubu = Grup("En çok ilgi gören ilanlar", _ilgiGrid);
        var bugunGrubu = Grup("Bugünkü randevular", _bugunGrid);

        var orta = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        orta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        orta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        orta.Controls.Add(grafikGrubu, 0, 0);
        orta.Controls.Add(ilgiGrubu, 1, 0);

        var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent };
        ana.RowStyles.Add(new RowStyle(SizeType.Absolute, 96f));
        ana.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        ana.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        ana.Controls.Add(kartlar, 0, 0);
        ana.Controls.Add(orta, 0, 1);
        ana.Controls.Add(bugunGrubu, 0, 2);
        IcerikAlani.Controls.Add(ana);

        GrafikHazirla();
    }

    private static GroupControl Grup(string baslik, Control icerik)
    {
        var g = new GroupControl { Text = baslik, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 8) };
        icerik.Dock = DockStyle.Fill;
        g.Controls.Add(icerik);
        return g;
    }

    private void GrafikHazirla()
    {
        _grafik.Legend.Visibility = DevExpress.Utils.DefaultBoolean.False;
        var seri = new DXC.Series("Görüntülenme", DXC.ViewType.Bar);
        seri.LabelsVisibility = DevExpress.Utils.DefaultBoolean.True;
        _grafik.Series.Add(seri);
    }

    protected override async Task VeriYukleAsync()
    {
        var dto = await Baglam.Servisler.CalistirAsync((k, ct) => k.Panel.GetirAsync(ct));
        var ozet = new PanelOzeti(dto);

        _kartBekleyen.Deger = ozet.BekleyenRandevu.ToString();
        _kartAktif.Deger = ozet.AktifIlan.ToString();
        _kartMusteri.Deger = ozet.Musteri.ToString();
        _kartBugun.Deger = ozet.BugunRandevuSayisi.ToString();

        var seri = _grafik.Series[0];
        seri.Points.Clear();
        foreach (var n in ozet.Grafik)
            seri.Points.Add(new DXC.SeriesPoint(n.Etiket, n.Deger));

        _ilgiGrid.DataSource = ozet.EnCokIlgiGoren.ToList();
        _bugunGrid.DataSource = ozet.BugunkuRandevular.ToList();
    }

    /// <summary>Renkli şeritli, büyük sayı gösteren özet kartı.</summary>
    private sealed class OzetKarti : PanelControl
    {
        private readonly LabelControl _deger;

        public OzetKarti(string baslik, Color vurgu)
        {
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 12, 0);
            Padding = new Padding(0);

            var serit = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = vurgu };
            var baslikEtiketi = new LabelControl { Text = baslik, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 28 };
            baslikEtiketi.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
            _deger = new LabelControl { Text = "-", Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
            _deger.Appearance.Font = new Font(Font.FontFamily, 26f, FontStyle.Bold);
            _deger.Appearance.ForeColor = vurgu;
            _deger.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;

            var icerik = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = new Padding(14, 6, 6, 6) };
            icerik.Controls.Add(_deger);
            icerik.Controls.Add(baslikEtiketi);
            _deger.BringToFront();

            Controls.Add(icerik);
            Controls.Add(serit);
            icerik.BringToFront();
        }

        public string Deger
        {
            get => _deger.Text;
            set => _deger.Text = value;
        }
    }
}
