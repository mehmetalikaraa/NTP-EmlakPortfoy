using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Formlar;
using DXC = DevExpress.XtraCharts;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Moduller;

/// <summary>Panel: 3 özet kartı ve bugünkü randevular; 14 günlük grafik ve ilgi listesi isteğe bağlı açılır. Kartlar ve satırlar ilgili kayda götürür. Veri IPanelServisi'nden gelir.</summary>
public sealed class PanelModulu : ModulKontrolu
{
    private readonly OzetKarti _kartBekleyen = new("Bekleyen randevu", Tasarim.IkSaat, Tasarim.Turuncu);
    private readonly OzetKarti _kartAktif = new("Aktif ilan", Tasarim.IkEv, Tasarim.Birincil);
    private readonly OzetKarti _kartMusteri = new("Müşteri", Tasarim.IkKisiler, Tasarim.Mavi);
    private readonly DXC.ChartControl _grafik = new() { Dock = DockStyle.Fill, BorderOptions = { Visibility = DevExpress.Utils.DefaultBoolean.False } };
    private readonly GridControl _ilgiGrid;
    private readonly GridControl _bugunGrid;

    /// <param name="git">Kart ya da randevu satırına tıklanınca ilgili sayfayı açan gezinme işlemi (ana form verir).</param>
    public PanelModulu(UygulamaBaglami baglam, Func<KayitHedefi, Task> git) : base(baglam, "Panel")
    {
        _kartBekleyen.Click += async (_, _) => await git(new KayitHedefi(HedefSayfa.BekleyenRandevular));
        _kartAktif.Click += async (_, _) => await git(new KayitHedefi(HedefSayfa.Ilanlar));
        _kartMusteri.Click += async (_, _) => await git(new KayitHedefi(HedefSayfa.Musteriler));

        var kartlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.Transparent };
        for (int i = 0; i < 3; i++) kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        foreach (var (k, i) in new[] { (_kartBekleyen, 0), (_kartAktif, 1), (_kartMusteri, 2) })
        {
            k.Margin = Tasarim.Olcek(new Padding(0, 0, i == 2 ? 0 : 16, 0));
            kartlar.Controls.Add(k, i, 0);
        }

        _ilgiGrid = UiYardimcisi.GridOlustur(out var ilgiView);
        SadeGrid(ilgiView);
        UiYardimcisi.Kolon(ilgiView, nameof(IlgiSatiri.Baslik), "İlan", 260);
        UiYardimcisi.Kolon(ilgiView, nameof(IlgiSatiri.Goruntulenme), "Görüntülenme", 90);
        UiYardimcisi.Kolon(ilgiView, nameof(IlgiSatiri.Favori), "Favori", 60);
        UiYardimcisi.BosDurum(ilgiView, "Aktif ilan yok.", Tasarim.IkEv);
        UiYardimcisi.SatirTiklama(ilgiView, async () =>
        {
            if (UiYardimcisi.Secili<IlgiSatiri>(ilgiView) is not { } s) return;
            using var f = new IlanDetayFormu(Baglam, s.IlanId);
            f.ShowDialog(FindForm());
            if (f.Degisti) await YenileAsync();
        });

        _bugunGrid = UiYardimcisi.GridOlustur(out var bugunView);
        SadeGrid(bugunView);
        UiYardimcisi.TarihKolonu(bugunView, nameof(RandevuSatiri.Baslangic), "Saat", "HH:mm", 70);
        UiYardimcisi.Kolon(bugunView, nameof(RandevuSatiri.IlanBaslik), "İlan", 260);
        UiYardimcisi.Kolon(bugunView, nameof(RandevuSatiri.TalepEden), "Kişi", 140);
        UiYardimcisi.Kolon(bugunView, nameof(RandevuSatiri.Telefon), "Telefon", 110);
        UiYardimcisi.Kolon(bugunView, nameof(RandevuSatiri.Durum), "Durum", 90);
        UiYardimcisi.BosDurum(bugunView, "Bugün randevun yok", Tasarim.IkTakvim);
        UiYardimcisi.SatirTiklama(bugunView, async () =>
        {
            if (UiYardimcisi.Secili<RandevuSatiri>(bugunView) is { } r)
                await git(new KayitHedefi(r.DurumDeger == RandevuDurumu.Onaylandi ? HedefSayfa.OnayliRandevular : HedefSayfa.BekleyenRandevular, r.Id));
        });

        var grafikGrubu = Grup("Son 14 gün görüntülenme", _grafik, sagBosluk: 16);
        var ilgiGrubu = Grup("En çok ilgi gören ilanlar", _ilgiGrid);
        var bugunGrubu = Grup("Bugünkü randevular", _bugunGrid);

        var orta = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        orta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        orta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        orta.Controls.Add(grafikGrubu, 0, 0);
        orta.Controls.Add(ilgiGrubu, 1, 0);

        // Ana ekran sade: 3 özet kartı + bugünkü randevular. Grafik ve ilgi listesi "İlgi ayrıntıları" düğmesiyle açılır.
        var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Color.Transparent };
        ana.RowStyles.Add(new RowStyle(SizeType.Absolute, Tasarim.Olcek(104f)));
        ana.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        ana.RowStyles.Add(new RowStyle(SizeType.Absolute, Tasarim.Olcek(52f)));
        ana.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));
        orta.Visible = false;
        var ayrinti = UiYardimcisi.Dugme("İlgi ayrıntıları ▾", () => Task.CompletedTask, 190);
        ayrinti.Location = new Point(0, Tasarim.Olcek(14));
        ayrinti.Click += (_, _) =>
        {
            orta.Visible = !orta.Visible;
            ana.RowStyles[3].Height = orta.Visible ? Tasarim.Olcek(300f) : 0f;
            ayrinti.Text = orta.Visible ? "İlgi ayrıntıları ▴" : "İlgi ayrıntıları ▾";
        };
        var ayrintiSatiri = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        ayrintiSatiri.Controls.Add(ayrinti);
        ana.Controls.Add(kartlar, 0, 0);
        ana.Controls.Add(bugunGrubu, 0, 1);
        ana.Controls.Add(ayrintiSatiri, 0, 2);
        ana.Controls.Add(orta, 0, 3);
        IcerikAlani.Controls.Add(ana);

        GrafikHazirla();
    }

    private static void SadeGrid(GridView v)
    {
        v.OptionsView.ShowGroupPanel = false;
        v.OptionsView.ShowAutoFilterRow = false;
        v.OptionsFind.AlwaysVisible = false;
        v.OptionsFind.AllowFindPanel = false;
        v.OptionsView.ShowColumnHeaders = true;
        v.RowHeight = Tasarim.Olcek(36);
    }

    private static KartPaneli Grup(string baslik, Control icerik, int sagBosluk = 0)
    {
        var k = new KartPaneli(baslik) { Dock = DockStyle.Fill, Margin = Tasarim.Olcek(new Padding(0, 16, sagBosluk, 0)) };
        icerik.Dock = DockStyle.Fill;
        k.Controls.Add(icerik);
        return k;
    }

    private void GrafikHazirla()
    {
        _grafik.Legend.Visibility = DevExpress.Utils.DefaultBoolean.False;
        _grafik.BackColor = Color.White;
        var seri = new DXC.Series("Görüntülenme", DXC.ViewType.Area);
        seri.LabelsVisibility = DevExpress.Utils.DefaultBoolean.False;
        if (seri.View is DXC.AreaSeriesView gorunum)
        {
            gorunum.Color = Tasarim.Birincil;
            gorunum.Transparency = 175;
            gorunum.Border.Color = Tasarim.Birincil;
            gorunum.Border.Thickness = 3;
            gorunum.MarkerVisibility = DevExpress.Utils.DefaultBoolean.True;
            gorunum.MarkerOptions.Kind = DXC.MarkerKind.Circle;
            gorunum.MarkerOptions.Size = 9;
            gorunum.MarkerOptions.BorderColor = Color.White;
            gorunum.MarkerOptions.BorderVisible = true;
        }
        _grafik.Series.Add(seri);
        if (_grafik.Diagram is DXC.XYDiagram xy)
        {
            xy.AxisY.NumericScaleOptions.GridAlignment = DXC.NumericGridAlignment.Ones;
            xy.AxisY.NumericScaleOptions.AutoGrid = false;
            xy.AxisY.NumericScaleOptions.CustomGridAlignment = 1;
            xy.AxisY.GridLines.Color = Tasarim.Kenar;
            xy.AxisY.Label.TextColor = Tasarim.YaziSoluk;
            xy.AxisX.Label.TextColor = Tasarim.YaziSoluk;
            xy.AxisX.GridLines.Visible = false;
            xy.AxisX.Color = Tasarim.Kenar;
            xy.AxisY.Color = Color.White;
            xy.AxisY.Label.Font = Tasarim.Font(9f);
            xy.AxisX.Label.Font = Tasarim.Font(9f);
            xy.DefaultPane.BackColor = Color.White;
            xy.DefaultPane.BorderVisible = false;
        }
    }

    protected override async Task VeriYukleAsync()
    {
        var dto = await Baglam.Servisler.CalistirAsync((k, ct) => k.Panel.GetirAsync(ct));
        var ozet = new PanelOzeti(dto);

        _kartBekleyen.Deger = ozet.BekleyenRandevu.ToString();
        _kartAktif.Deger = ozet.AktifIlan.ToString();
        _kartMusteri.Deger = ozet.Musteri.ToString();

        var seri = _grafik.Series[0];
        seri.Points.Clear();
        foreach (var n in ozet.Grafik)
            seri.Points.Add(new DXC.SeriesPoint(n.Etiket, n.Deger));

        _ilgiGrid.DataSource = ozet.EnCokIlgiGoren.ToList();
        _bugunGrid.DataSource = ozet.BugunkuRandevular.ToList();
    }
}
