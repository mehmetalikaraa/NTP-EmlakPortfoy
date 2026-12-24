using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraReports.UI;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Raporlar;
using DXC = DevExpress.XtraCharts;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Moduller;

/// <summary>Kazanç: kapatılan satış ve kiralamalar, son 12 ayın komisyon grafiği ve kazanç raporu. Ayrıntı satıra çift tıklayınca açılır.</summary>
public sealed class KazancModulu : ModulKontrolu
{
    private readonly OzetKarti _kartBuAy = new("Bu ay komisyon", "\uE8C7", Tasarim.Birincil);
    private readonly OzetKarti _kartYil = new("Son 12 ay komisyon", Tasarim.IkGrafik, Tasarim.Mavi);
    private readonly OzetKarti _kartAdet = new("Satış / kiralama", Tasarim.IkEv, Tasarim.Turuncu);
    private readonly DXC.ChartControl _grafik = new() { Dock = DockStyle.Fill, BackColor = Color.White, BorderOptions = { Visibility = DevExpress.Utils.DefaultBoolean.False } };
    private readonly GridControl _grid;
    private readonly GridView _view;

    public KazancModulu(UygulamaBaglami baglam) : base(baglam, "Kazanç")
    {
        _grid = UiYardimcisi.GridOlustur(out _view);
        UiYardimcisi.GizliIdKolonu(_view);
        var tarih = UiYardimcisi.TarihKolonu(_view, nameof(SatisSatiri.Tarih), "Tarih", "dd.MM.yyyy", 90);
        UiYardimcisi.Kolon(_view, nameof(SatisSatiri.IlanBaslik), "İlan", 280);
        UiYardimcisi.Kolon(_view, nameof(SatisSatiri.Tur), "İşlem", 85);
        UiYardimcisi.Kolon(_view, nameof(SatisSatiri.AliciAd), "Alıcı / kiracı", 150);
        UiYardimcisi.ParaKolonu(_view, nameof(SatisSatiri.SonFiyat), "Son fiyat (₺)", 120);
        var komisyon = UiYardimcisi.ParaKolonu(_view, nameof(SatisSatiri.Komisyon), "Komisyon (₺)", 120);
        UiYardimcisi.KayitSayisiGoster(_view, tarih);
        komisyon.Summary.Add(DevExpress.Data.SummaryItemType.Sum, komisyon.FieldName, "{0:N0} ₺");
        UiYardimcisi.SatirCiftTiklama(_view, AyrintiAsync);
        UiYardimcisi.BosDurum(_view, "Henüz kapatılmış satış veya kiralama yok.", Tasarim.IkGrafik);

        var arac = UiYardimcisi.AracCubugu(
            ("Rapor önizleme", OnizlemeAsync),
            ("Rapor → PDF", () => DisaAktarAsync("PDF dosyası (*.pdf)|*.pdf", ".pdf")),
            ("Rapor → Excel", () => DisaAktarAsync("Excel çalışma kitabı (*.xlsx)|*.xlsx", ".xlsx")),
            ("Satışı geri al", GeriAlAsync),
            ("Yenile", YenileAsync));

        var kartlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Color.Transparent };
        foreach (var (k, i) in new[] { (_kartBuAy, 0), (_kartYil, 1), (_kartAdet, 2) })
        {
            kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            k.Margin = Tasarim.Olcek(new Padding(0, 0, i == 2 ? 0 : 16, 0));
            kartlar.Controls.Add(k, i, 0);
        }

        var grafikKarti = new KartPaneli("Aylık komisyon (₺)") { Dock = DockStyle.Fill, Margin = Tasarim.Olcek(new Padding(0, 16, 0, 0)) };
        grafikKarti.Controls.Add(_grafik);
        var listeKarti = new KartPaneli(ic: 6) { Dock = DockStyle.Fill, Margin = Tasarim.Olcek(new Padding(0, 16, 0, 0)) };
        listeKarti.Controls.Add(_grid);

        var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent };
        ana.RowStyles.Add(new RowStyle(SizeType.Absolute, Tasarim.Olcek(104f)));
        ana.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));
        ana.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
        ana.Controls.Add(kartlar, 0, 0);
        ana.Controls.Add(grafikKarti, 0, 1);
        ana.Controls.Add(listeKarti, 0, 2);

        IcerikAlani.Controls.Add(ana);
        IcerikAlani.Controls.Add(arac);
        ana.BringToFront();
        GrafikHazirla();
    }

    private void GrafikHazirla()
    {
        _grafik.Legend.Visibility = DevExpress.Utils.DefaultBoolean.False;
        var seri = new DXC.Series("Komisyon", DXC.ViewType.Bar) { ArgumentScaleType = DXC.ScaleType.Qualitative, LabelsVisibility = DevExpress.Utils.DefaultBoolean.False };
        if (seri.View is DXC.BarSeriesView gorunum)
        {
            gorunum.Color = Tasarim.Birincil;
            gorunum.BarWidth = 0.55;
            gorunum.FillStyle.FillMode = DXC.FillMode.Solid;
            gorunum.Border.Visibility = DevExpress.Utils.DefaultBoolean.False;
        }
        seri.CrosshairLabelPattern = "{A}: {V:N0} ₺";
        _grafik.Series.Add(seri);
        if (_grafik.Diagram is DXC.XYDiagram xy)
        {
            xy.AxisY.Label.TextPattern = "{V:N0}";
            xy.AxisY.GridLines.Color = Color.FromArgb(235, 239, 244);
            xy.AxisY.Color = Color.White;
            xy.AxisX.Color = Tasarim.Kenar;
            xy.AxisX.GridLines.Visible = false;
            xy.AxisX.Label.TextColor = Tasarim.YaziSoluk;
            xy.AxisY.Label.TextColor = Tasarim.YaziSoluk;
            xy.AxisX.Label.Font = Tasarim.Font(9f);
            xy.AxisY.Label.Font = Tasarim.Font(9f);
            xy.DefaultPane.BackColor = Color.White;
            xy.DefaultPane.BorderVisible = false;
        }
    }

    protected override async Task VeriYukleAsync()
    {
        var odak = Secili?.Id;
        var (ozet, satislar) = await Baglam.Servisler.CalistirAsync(async (k, ct) =>
            (await k.Satislar.KazancAsync(12, ct), await k.Satislar.ListeleAsync(null, null, ct)));

        _kartBuAy.Deger = Bicimlendirici.Para(ozet.BuAyKomisyon);
        _kartYil.Deger = Bicimlendirici.Para(ozet.ToplamKomisyon);
        _kartAdet.Deger = $"{ozet.SatisSayisi} / {ozet.KiralamaSayisi}";

        var seri = _grafik.Series[0];
        seri.Points.Clear();
        foreach (var a in ozet.Aylar)
            seri.Points.Add(new DXC.SeriesPoint(a.Ay.ToString("MMM yy", Bicimlendirici.Tr), (double)a.Komisyon));

        _grid.DataSource = satislar.Select(s => new SatisSatiri(s)).ToList();
        UiYardimcisi.IdyeOdaklan(_view, odak);
    }

    private SatisSatiri? Secili => UiYardimcisi.Secili<SatisSatiri>(_view);

    private Task AyrintiAsync()
    {
        if (Secili is { } s) Mesajlar.Bilgi(s.Ayrinti, s.Tur + " ayrıntısı");
        return Task.CompletedTask;
    }

    private async Task GeriAlAsync()
    {
        if (Secili is not { } s) { Mesajlar.Bilgi("Önce listeden bir kayıt seçin."); return; }
        if (!Mesajlar.Onay($"\"{s.IlanBaslik}\" kaydı silinecek ve ilan yeniden Aktif olacak. Devam edilsin mi?", "Satışı geri al")) return;
        if (await GuvenliCalistirAsync(() => Baglam.Servisler.CalistirAsync((k, ct) => k.Satislar.GeriAlAsync(s.Id, ct)))) await YenileAsync();
    }

    // ---------- Rapor ----------

    /// <summary>Listede o an görünen (süzülmüş/sıralanmış) kayıtlardan rapor.</summary>
    private KazancRaporu? RaporOlustur()
    {
        var satirlar = Enumerable.Range(0, _view.RowCount).Select(_view.GetVisibleRowHandle).Where(h => h >= 0)
            .Select(h => _view.GetRow(h)).OfType<SatisSatiri>().ToList();
        if (satirlar.Count == 0) { Mesajlar.Bilgi("Rapora eklenecek satış yok."); return null; }
        var rapor = new KazancRaporu(satirlar, $"Danışman: {Baglam.Emlakci.AdSoyad}  |  Düzenlenme: {DateTime.Now:dd.MM.yyyy HH:mm}");
        rapor.CreateDocument();
        return rapor;
    }

    private Task OnizlemeAsync()
    {
        try
        {
            if (RaporOlustur() is not { } rapor) return Task.CompletedTask;
            using (rapor)
            using (var arac = new ReportPrintTool(rapor))
                arac.ShowPreviewDialog();
        }
        catch (Exception e) { HataGoster(e); }
        return Task.CompletedTask;
    }

    private Task DisaAktarAsync(string filtre, string uzanti)
    {
        try
        {
            if (RaporOlustur() is not { } rapor) return Task.CompletedTask;
            using (rapor)
            {
                using var dlg = new SaveFileDialog { Filter = filtre, FileName = "kazanc-raporu" + uzanti, OverwritePrompt = true, Title = "Dışa aktar" };
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return Task.CompletedTask;
                if (uzanti == ".pdf") rapor.ExportToPdf(dlg.FileName);
                else rapor.ExportToXlsx(dlg.FileName);
                if (Mesajlar.Onay("Dosya kaydedildi. Şimdi açılsın mı?", "Dışa aktarıldı")) UiYardimcisi.DosyaAc(dlg.FileName);
            }
        }
        catch (Exception e) { HataGoster(e); }
        return Task.CompletedTask;
    }
}
