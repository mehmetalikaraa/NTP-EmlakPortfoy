using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Altyapi;

/// <summary>İlan satıldı/kiralandı yapılmadan önceki ortak uyarı (ilan formu ve "Durum değiştir" menüsü).</summary>
public static class IlanKapatma
{
    /// <summary>Açık randevu varsa sayısını söyleyip onay ister; yoksa ya da ilan kapanmıyorsa sormadan true döner.</summary>
    public static async Task<bool> OnaylaAsync(UygulamaBaglami baglam, int ilanId, IlanDurumu yeni)
    {
        if (!IlanServisi.KapandiMi(yeni)) return true;
        var ozet = await baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.RandevuOzetiAsync(ilanId, ct));
        return ozet.Acik == 0 || baglam.Mesajlar.Onay(
            $"Bu ilanın {ozet.Acik} açık randevusu var. İlan \"{Etiketler.Durum(yeni)}\" olunca bu randevular iptal edilecek. Devam edilsin mi?", "Açık randevular");
    }
}
