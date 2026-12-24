using DevExpress.XtraEditors;
using Emlak.Data;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>Tek randevunun ayrıntısı: onayla / reddet / iptal, WhatsApp mesajı ve talep edeni müşteriye çevirme. Yalnızca o an geçerli düğmeler görünür.</summary>
public sealed class RandevuDetayFormu : XtraForm
{
    private readonly UygulamaBaglami _baglam;
    private RandevuSatiri _satir;
    private readonly Label _baslik = new() { Dock = DockStyle.Top, Height = Tasarim.Olcek(34), ForeColor = Tasarim.Yazi, Font = Tasarim.Font(14f, FontStyle.Bold), AutoEllipsis = true };
    private readonly Label _bilgi = new() { Dock = DockStyle.Fill, ForeColor = Tasarim.Yazi, Font = Tasarim.Font(10.5f), Padding = Tasarim.Olcek(new Padding(0, 6, 0, 0)) };
    private readonly SimpleButton _onayla, _reddet, _iptal, _whatsapp, _cevir;

    /// <summary>Pencere açıkken randevu değiştiyse true (liste/takvim yenilenir).</summary>
    public bool Degisti { get; private set; }

    public RandevuDetayFormu(UygulamaBaglami baglam, RandevuSatiri satir)
    {
        _baglam = baglam;
        _satir = satir;
        Text = "Randevu";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = Tasarim.Olcek(new Size(620, 330));
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;

        _onayla = UiYardimcisi.Dugme("Onayla", () => DurumAsync((k, ct) => k.Randevular.OnaylaAsync(_satir.Id, ct)), 0, birincil: true);
        _reddet = UiYardimcisi.Dugme("Reddet", () => DurumAsync((k, ct) => k.Randevular.ReddetAsync(_satir.Id, ct), "Randevu talebi reddedilsin mi?"));
        _iptal = UiYardimcisi.Dugme("İptal et", () => DurumAsync((k, ct) => k.Randevular.IptalAsync(_satir.Id, ct), "Randevu iptal edilsin mi?"));
        _whatsapp = UiYardimcisi.Dugme("WhatsApp", WhatsAppAsync);
        _cevir = UiYardimcisi.Dugme("Müşteriye çevir", CevirAsync);
        var kapat = new SimpleButton { Text = "Kapat", Width = Tasarim.Olcek(90), Height = Tasarim.Olcek(36), DialogResult = DialogResult.Cancel, Dock = DockStyle.Right };

        var akis = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        akis.Controls.AddRange(new Control[] { _onayla, _reddet, _iptal, _whatsapp, _cevir });
        var alt = new Panel { Dock = DockStyle.Bottom, Height = Tasarim.Olcek(40), BackColor = Color.Transparent };
        alt.Controls.Add(akis);
        alt.Controls.Add(kapat);
        akis.BringToFront();

        Padding = Tasarim.Olcek(new Padding(22, 18, 22, 16));
        Controls.Add(_bilgi);
        Controls.Add(_baslik);
        Controls.Add(alt);
        _bilgi.BringToFront();
        CancelButton = kapat;
        Doldur();
    }

    public static string CevirmeMetni(MusteriyeCevirmeSonucu s) => s.Yeni
        ? $"{s.Musteri.AdSoyad} müşterilere eklendi."
        : $"Bu telefon zaten kayıtlı; randevu {s.Musteri.AdSoyad} adlı müşteriye bağlandı.";

    private void Doldur()
    {
        _baslik.Text = _satir.TalepEden;
        var satirlar = new List<string>
        {
            $"Durum:  {_satir.Durum}",
            $"Zaman:  {_satir.Baslangic.ToString("d MMMM yyyy dddd, HH:mm", Bicimlendirici.Tr)} – {_satir.Bitis:HH:mm}",
            $"İlan:  {_satir.IlanBaslik}",
            $"Telefon:  {_satir.Telefon}",
            $"Müşteri kaydı:  {(_satir.MusteriKayitli ? "var" : "yok")}"
        };
        if (_satir.Not.Length > 0) satirlar.Add($"Not:  {_satir.Not}");
        _bilgi.Text = string.Join(Environment.NewLine, satirlar);
        // İlan başlığı ve notta "&" görünür kalsın (Label kısayol harfi saymasın).
        _bilgi.UseMnemonic = _baslik.UseMnemonic = false;

        _onayla.Visible = _reddet.Visible = _satir.Bekliyor;
        _iptal.Visible = _satir.DurumDeger == RandevuDurumu.Onaylandi;
        _cevir.Visible = !_satir.MusteriKayitli;
    }

    private async Task DurumAsync(Func<ServisKapsami, CancellationToken, Task<Randevu>> islem, string? onay = null)
    {
        if (onay is not null && !_baglam.Mesajlar.Onay(onay)) return;
        await CalistirAsync(async () => _satir = new RandevuSatiri((await _baglam.Servisler.CalistirAsync(islem)).ToDto()));
    }

    private Task CevirAsync() => CalistirAsync(async () =>
    {
        var s = await _baglam.Servisler.CalistirAsync((k, ct) => k.Randevular.MusteriyeCevirAsync(_satir.Id, ct));
        _satir = new RandevuSatiri(_satir.Kaynak with { MusteriId = s.Musteri.Id });
        _baglam.Mesajlar.Bilgi(CevirmeMetni(s));
    });

    private Task WhatsAppAsync()
    {
        WhatsAppGonderici.Ac(_baglam, _satir.Telefon,
            WhatsApp.RandevuMesaji(_satir.TalepEden, _satir.IlanBaslik, _satir.Kaynak.Baslangic, _satir.DurumDeger));
        return Task.CompletedTask;
    }

    private async Task CalistirAsync(Func<Task> islem)
    {
        Enabled = false; // işlem sürerken ikinci tıklama olmasın
        try
        {
            await islem();
            Degisti = true;
            Doldur();
        }
        catch (Emlak.Data.Hatalar.EmlakHatasi e) { _baglam.Mesajlar.Uyari(HataCevirici.Cevir(e)); }
        catch (Exception e) { _baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); }
        finally { Enabled = true; }
    }
}
