using System.IO;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.Data.Hatalar;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>
/// Bir müşteriye uyan ilanları uyum yüzdesiyle (ilerleme çubuğu) listeler; işaretlenen ilanlardan portföy PDF'i ve
/// yapay zeka müşteri notu üretir. Hem Müşteriler penceresinde hem Portföy PDF sayfasında kullanılır.
/// </summary>
public sealed class EslesenIlanlarPaneli : XtraUserControl
{
    private readonly UygulamaBaglami _baglam;
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly SpinEdit _esik = new();
    private readonly LabelControl _bilgi = new() { Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private int? _musteriId;
    private string _musteriAdi = "";

    public EslesenIlanlarPaneli(UygulamaBaglami baglam)
    {
        _baglam = baglam;
        Dock = DockStyle.Fill;

        _grid = UiYardimcisi.GridOlustur(out _view, cokluSecim: true);
        _view.OptionsView.ShowGroupPanel = false;
        UiYardimcisi.GizliIdKolonu(_view);
        UiYardimcisi.YuzdeCubuguKolonu(_grid, _view, nameof(EslesenIlanSatiri.Uyum), "Uyum %", 130);
        UiYardimcisi.Kolon(_view, nameof(EslesenIlanSatiri.Baslik), "İlan", 280);
        UiYardimcisi.Kolon(_view, nameof(EslesenIlanSatiri.Tur), "Tür", 70);
        UiYardimcisi.ParaKolonu(_view, nameof(EslesenIlanSatiri.Fiyat), "Fiyat (₺)", 110);
        UiYardimcisi.Kolon(_view, nameof(EslesenIlanSatiri.Konum), "Konum", 160);
        UiYardimcisi.Kolon(_view, nameof(EslesenIlanSatiri.OdaSayisi), "Oda", 55);
        UiYardimcisi.Kolon(_view, nameof(EslesenIlanSatiri.M2), "m²", 60);
        _view.SortInfo.Add(_view.Columns[nameof(EslesenIlanSatiri.Uyum)], DevExpress.Data.ColumnSortOrder.Descending);

        UiYardimcisi.BosDurum(_view, () => _musteriId is null
            ? "Uygun ilanları görmek için bir müşteri seçin."
            : "Bu müşteriye uyan aktif ilan yok. Uyum eşiğini düşürmeyi deneyin.", Tasarim.IkEv);

        _esik.Width = LogicalToDeviceUnits(70);
        _esik.Properties.MinValue = 0;
        _esik.Properties.MaxValue = 100;
        _esik.Properties.IsFloatValue = false;
        _esik.Value = EslestirmeServisi.VarsayilanEsik;
        _esik.Margin = new Padding(0, 5, 12, 0);
        _esik.EditValueChanged += async (_, _) => await YenileAsync();

        var arac = UiYardimcisi.AracCubugu(
            ("Tümünü seç", () => { _view.SelectAll(); return Task.CompletedTask; }),
            ("Seçimi temizle", () => { _view.ClearSelection(); return Task.CompletedTask; }),
            ("Portföy PDF oluştur", PdfOlusturAsync),
            ("AI ile müşteri notu", AiNotAsync));
        var akis = UiYardimcisi.AkisPaneli(arac);
        akis.Controls.Add(new LabelControl { Text = "En düşük uyum %:", Margin = new Padding(12, 10, 4, 0), AutoSizeMode = LabelAutoSizeMode.Default });
        akis.Controls.Add(_esik);

        Controls.Add(_grid);
        Controls.Add(_bilgi);
        Controls.Add(arac);
        _grid.BringToFront();
    }

    /// <summary>Listeyi belirtilen müşteri için yükler (null: boş liste).</summary>
    public async Task MusteriyiYukleAsync(int? musteriId, string musteriAdi = "")
    {
        _musteriId = musteriId;
        _musteriAdi = musteriAdi;
        await YenileAsync();
    }

    private async Task YenileAsync()
    {
        if (_musteriId is not { } id)
        {
            _grid.DataSource = new List<EslesenIlanSatiri>();
            _bilgi.Text = "";
            return;
        }

        try
        {
            var esik = (int)_esik.Value;
            var eslesenler = await _baglam.Servisler.CalistirAsync((k, ct) => k.Portfoy.EslesenIlanlarAsync(id, esik, ct));
            _grid.DataSource = eslesenler.Select(e => new EslesenIlanSatiri(e)).ToList();
            _bilgi.Text = eslesenler.Count == 0
                ? ""
                : $"{eslesenler.Count} ilan bulundu. Portföye eklemek istediklerinizi işaretleyin.";
        }
        catch (Exception e)
        {
            _baglam.Mesajlar.Hata(HataCevirici.Cevir(e));
        }
    }

    private async Task PdfOlusturAsync()
    {
        if (_musteriId is not { } musteriId) { _baglam.Mesajlar.Bilgi("Önce bir müşteri seçin."); return; }
        var secilen = UiYardimcisi.SeciliSatirlar<EslesenIlanSatiri>(_view);
        if (secilen.Count == 0) { _baglam.Mesajlar.Bilgi("Portföye eklenecek ilanları onay kutularından işaretleyin."); return; }

        using var dlg = new SaveFileDialog
        {
            Title = "Portföy PDF'ini kaydet",
            Filter = "PDF dosyası (*.pdf)|*.pdf",
            FileName = $"portfoy-{DosyaAdinaUygun(_musteriAdi)}-{DateTime.Now:yyyyMMdd}.pdf",
            OverwritePrompt = true
        };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;

        UseWaitCursor = true;
        try
        {
            var dto = new PortfoyOlusturDto { MusteriId = musteriId, IlanIdleri = secilen.Select(s => s.Id).ToList() };
            var tercih = _baglam.Tercihler;
            var sonuc = await _baglam.Servisler.CalistirAsync((k, ct) => k.Portfoy.PdfOlusturAsync(dto, tercih.EmlakciAdi, tercih.GenelUrl, ct));
            await File.WriteAllBytesAsync(dlg.FileName, sonuc.Pdf);
            if (_baglam.Mesajlar.Onay($"Portföy PDF'i kaydedildi ({secilen.Count} ilan).{Environment.NewLine}Şimdi açılsın mı?", "Portföy hazır"))
                UiYardimcisi.DosyaAc(dlg.FileName);
        }
        catch (DogrulamaHatasi e) { _baglam.Mesajlar.Uyari(HataCevirici.Cevir(e), "Geçersiz seçim"); }
        catch (Exception e) { _baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); }
        finally { UseWaitCursor = false; }
    }

    private async Task AiNotAsync()
    {
        if (_musteriId is not { } musteriId) { _baglam.Mesajlar.Bilgi("Önce bir müşteri seçin."); return; }
        var secilen = UiYardimcisi.SeciliSatirlar<EslesenIlanSatiri>(_view);
        if (secilen.Count == 0) { _baglam.Mesajlar.Bilgi("Not için en az bir ilanı işaretleyin."); return; }

        UseWaitCursor = true;
        try
        {
            var musteri = await _baglam.Servisler.CalistirAsync((k, ct) => k.Musteriler.GetirAsync(musteriId, ct));
            var ilanlar = secilen.Select(s => s.Kaynak.Ilan).ToList();
            var not = await _baglam.Ai.PortfoyNotuUretAsync(musteri, ilanlar);
            using var f = new MetinGosterFormu($"Müşteri notu - {musteri.AdSoyad}", not.Trim());
            f.ShowDialog(FindForm());
        }
        catch (EmlakHatasi e) { _baglam.Mesajlar.Uyari(e.Message, "Yapay zeka"); }
        catch (Exception e) { _baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); }
        finally { UseWaitCursor = false; }
    }

    private static string DosyaAdinaUygun(string ad)
    {
        var temiz = string.Concat(ad.Where(c => !Path.GetInvalidFileNameChars().Contains(c) && !char.IsWhiteSpace(c)));
        return string.IsNullOrEmpty(temiz) ? "musteri" : temiz;
    }
}
