using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Servisler;

namespace Emlak.WinForms.Altyapi;

/// <summary>WhatsApp'ı tarayıcıda hazır mesajla açar. Mesajı göndermez; "Gönder"e emlakçı basar.</summary>
public static class WhatsAppGonderici
{
    public static void Ac(UygulamaBaglami baglam, string? telefon, string mesaj)
    {
        if (WhatsApp.Baglanti(telefon, mesaj) is not { } adres)
        {
            baglam.Mesajlar.Uyari("Bu kişinin geçerli bir telefon numarası yok. Numarayı 0532 000 00 00 biçiminde kaydedin.");
            return;
        }
        try { UiYardimcisi.DosyaAc(adres); }
        catch (Exception e) { baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); }
    }

    /// <summary>Müşteri seçtirir ve ilanı sayfa bağlantısıyla birlikte ona yazılmış mesaj olarak açar.</summary>
    public static async Task IlanGonderAsync(IWin32Window? sahip, UygulamaBaglami baglam, Ilan ilan)
    {
        if (ilan.Durum != IlanDurumu.Aktif)
        {
            baglam.Mesajlar.Bilgi("Yalnızca aktif ilanlar müşteriye gönderilebilir.");
            return;
        }
        var link = baglam.Tercihler.IlanAdresi(ilan.HerkeseAcikKod);
        if (Uri.TryCreate(link, UriKind.Absolute, out var adres) && adres.IsLoopback)
        {
            baglam.Mesajlar.Uyari("Site adresi bu bilgisayarı gösteriyor, müşteri açamaz. Önce Ayarlar sayfasında site adresini yazın.");
            return;
        }

        List<Musteri> musteriler;
        try { musteriler = await baglam.Servisler.CalistirAsync((k, ct) => k.Musteriler.ListeleAsync(null, ct)); }
        catch (Exception e) { baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); return; }
        musteriler = musteriler.Where(m => TelefonNumarasi.Uluslararasi(m.Telefon) is not null).ToList();
        if (musteriler.Count == 0) { baglam.Mesajlar.Bilgi("Telefonu kayıtlı bir müşteri yok."); return; }

        var secim = new LookUpEdit();
        secim.Properties.DataSource = musteriler.Select(m => new Secenek<int>($"{m.AdSoyad}  ({m.Telefon})", m.Id)).ToList();
        secim.Properties.DisplayMember = nameof(Secenek<int>.Etiket);
        secim.Properties.ValueMember = nameof(Secenek<int>.Deger);
        secim.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek<int>.Etiket), ""));
        secim.Properties.ShowHeader = false;
        secim.Properties.NullText = "Müşteri seçin…";
        var secilen = XtraInputBox.Show(new XtraInputBoxArgs
        {
            Owner = sahip,
            Caption = "WhatsApp ile gönder",
            Prompt = "İlan hangi müşteriye gönderilsin?",
            Editor = secim,
            DefaultResponse = null
        });
        if (secilen is not int id) return;
        var musteri = musteriler.First(m => m.Id == id);
        Ac(baglam, musteri.Telefon, WhatsApp.IlanMesaji(musteri.AdSoyad, ilan, link));
    }
}
