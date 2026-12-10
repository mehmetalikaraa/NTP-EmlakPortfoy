using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Data.Services;

namespace Emlak.WinForms.Core.Servisler;

/// <summary>Sayfalı ilan servisini tek çağrıda tüm sonuçlara çevirir (servis sayfa boyutunu 100 ile sınırlar).</summary>
public static class IlanYukleyici
{
    public const int SayfaBoyutu = 100;
    private const int EmniyetSiniri = 10_000; // sonsuz döngüye karşı üst sınır (sayfa sayısı değil kayıt sayısı)

    public static async Task<List<Ilan>> TumunuGetirAsync(IIlanServisi servis, IlanFiltre? filtre = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(servis);
        var sonuc = new List<Ilan>();
        for (int sayfa = 1; ; sayfa++)
        {
            var s = await servis.ListeleAsync(filtre ?? new IlanFiltre(), sayfa, SayfaBoyutu, ct);
            sonuc.AddRange(s.Ogeler);
            if (s.Ogeler.Count == 0 || sonuc.Count >= s.Toplam || sonuc.Count >= EmniyetSiniri) break;
        }
        return sonuc;
    }
}
