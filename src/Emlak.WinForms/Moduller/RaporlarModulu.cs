using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraReports.UI;
using Emlak.Data.Repositories;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Emlak.WinForms.Raporlar;

namespace Emlak.WinForms.Moduller;

/// <summary>Raporlar: ilan listesini XtraReport ile önizleme/PDF/Excel; gridi doğrudan Excel/PDF'e dışa aktarma.</summary>
public sealed class RaporlarModulu : ModulKontrolu
{
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly ComboBoxEdit _durumFiltresi = UiYardimcisi.SecenekKutusu(Etiketler.DurumFiltreleri());
    private readonly LabelControl _bilgi = new() { Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.Vertical };

    public RaporlarModulu(UygulamaBaglami baglam) : base(baglam, "Raporlar")
    {
        _grid = UiYardimcisi.GridOlustur(out _view);
        UiYardimcisi.GizliIdKolonu(_view);
        var baslik = UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Baslik), "Başlık", 280);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Tur), "Tür", 70);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Tip), "Tip", 70);
        UiYardimcisi.ParaKolonu(_view, nameof(IlanSatiri.Fiyat), "Fiyat (₺)", 110);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Konum), "Konum", 200);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.OdaSayisi), "Oda", 55);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.M2), "m²", 60);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Durum), "Durum", 80);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Goruntulenme), "Görüntülenme", 85);
        UiYardimcisi.KayitSayisiGoster(_view, baslik);
        UiYardimcisi.BosDurum(_view, "Bu durumda ilan yok.", Tasarim.IkGrafik);

        var arac = UiYardimcisi.AracCubugu(
            ("Rapor önizleme", OnizlemeAsync),
            ("Rapor → PDF", () => RaporDisaAktarAsync("PDF dosyası (*.pdf)|*.pdf", ".pdf")),
            ("Rapor → Excel", () => RaporDisaAktarAsync("Excel çalışma kitabı (*.xlsx)|*.xlsx", ".xlsx")),
            ("Liste → Excel", () => GridDisaAktarAsync("Excel çalışma kitabı (*.xlsx)|*.xlsx", ".xlsx")),
            ("Liste → PDF", () => GridDisaAktarAsync("PDF dosyası (*.pdf)|*.pdf", ".pdf")));
        var akis = UiYardimcisi.AkisPaneli(arac);
        _durumFiltresi.Width = Tasarim.Olcek(130);
        _durumFiltresi.Margin = Tasarim.Olcek(new System.Windows.Forms.Padding(12, 5, 0, 0));
        _durumFiltresi.SelectedIndexChanged += async (_, _) => await YenileAsync();
        akis.Controls.Add(new LabelControl { Text = "Durum:", Margin = Tasarim.Olcek(new System.Windows.Forms.Padding(12, 10, 4, 0)), AutoSizeMode = LabelAutoSizeMode.Default });
        akis.Controls.Add(_durumFiltresi);

        _bilgi.Text = "Rapor ve dışa aktarımlar, listede o anda görünen (filtrelenmiş/sıralanmış) satırları içerir.";

        var kart = new KartPaneli(ic: 6) { Dock = DockStyle.Fill };
        kart.Controls.Add(_grid);
        _bilgi.Appearance.ForeColor = Tasarim.YaziSoluk;
        _bilgi.Padding = Tasarim.Olcek(new System.Windows.Forms.Padding(4, 8, 0, 0));
        IcerikAlani.Controls.Add(kart);
        IcerikAlani.Controls.Add(_bilgi);
        IcerikAlani.Controls.Add(arac);
        kart.BringToFront();
    }

    protected override async Task VeriYukleAsync()
    {
        var filtre = new IlanFiltre { Durum = UiYardimcisi.SecimOku<IlanDurumu?>(_durumFiltresi), EmlakciId = Baglam.Emlakci.Id };
        var ilanlar = await Baglam.Servisler.CalistirAsync((k, ct) => IlanYukleyici.TumunuGetirAsync(k.Ilanlar, filtre, ct));
        _grid.DataSource = IlanSatiri.Listele(ilanlar);
    }

    /// <summary>Gridde o an görünen (filtre/sıra uygulanmış) satırlar; gruplama satırları atlanır.</summary>
    private List<IlanSatiri> GorunenSatirlar()
    {
        var liste = new List<IlanSatiri>();
        for (int i = 0; i < _view.RowCount; i++)
        {
            var handle = _view.GetVisibleRowHandle(i);
            if (handle >= 0 && _view.GetRow(handle) is IlanSatiri s) liste.Add(s);
        }
        return liste;
    }

    private IlanListesiRaporu? RaporOlustur()
    {
        var satirlar = GorunenSatirlar();
        if (satirlar.Count == 0)
        {
            Mesajlar.Bilgi("Rapora eklenecek ilan yok.");
            return null;
        }
        var durum = _durumFiltresi.Text;
        var alt = $"Düzenlenme: {DateTime.Now:dd.MM.yyyy HH:mm}  |  Durum süzgeci: {durum}  |  {satirlar.Count} kayıt";
        var rapor = new IlanListesiRaporu(satirlar, "İlan Listesi", alt);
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

    private Task RaporDisaAktarAsync(string filtre, string uzanti)
    {
        try
        {
            var yol = DosyaYoluSor(filtre, "ilan-listesi" + uzanti);
            if (yol is null || RaporOlustur() is not { } rapor) return Task.CompletedTask;
            using (rapor)
            {
                if (uzanti == ".pdf") rapor.ExportToPdf(yol);
                else rapor.ExportToXlsx(yol);
            }
            Acmayi(yol);
        }
        catch (Exception e) { HataGoster(e); }
        return Task.CompletedTask;
    }

    private Task GridDisaAktarAsync(string filtre, string uzanti)
    {
        try
        {
            var yol = DosyaYoluSor(filtre, "ilan-listesi-tablo" + uzanti);
            if (yol is null) return Task.CompletedTask;
            if (uzanti == ".pdf") _grid.ExportToPdf(yol);
            else _grid.ExportToXlsx(yol);
            Acmayi(yol);
        }
        catch (Exception e) { HataGoster(e); }
        return Task.CompletedTask;
    }

    private string? DosyaYoluSor(string filtre, string varsayilanAd)
    {
        using var dlg = new SaveFileDialog { Filter = filtre, FileName = varsayilanAd, OverwritePrompt = true, Title = "Dışa aktar" };
        return dlg.ShowDialog(FindForm()) == DialogResult.OK ? dlg.FileName : null;
    }

    private void Acmayi(string yol)
    {
        if (Mesajlar.Onay("Dosya kaydedildi. Şimdi açılsın mı?", "Dışa aktarıldı")) UiYardimcisi.DosyaAc(yol);
    }
}
