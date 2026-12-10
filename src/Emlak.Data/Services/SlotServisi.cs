using Emlak.Data.Models;

namespace Emlak.Data.Services;

/// <summary>Çalışma saatlerinden 30 dk'lık slot türetir (saf mantık, veritabanı yok).</summary>
public static class SlotServisi
{
    public static readonly TimeSpan SlotSuresi = TimeSpan.FromMinutes(30);
    public const int MaksimumGunIleri = 60;

    /// <param name="tarih">Yerel tarih.</param>
    /// <param name="mesgul">Bekleyen/onaylı randevuların (başlangıç, bitiş) UTC aralıkları.</param>
    public static List<DateTime> BosSlotlar(DateOnly tarih, IEnumerable<MusaitSaat> saatler, IEnumerable<(DateTime Bas, DateTime Bit)> mesgul, DateTime simdiUtc)
    {
        var sonuc = new List<DateTime>();
        var mesgulListe = mesgul.ToList();
        int gun = (int)tarih.DayOfWeek;
        foreach (var aralik in saatler.Where(s => s.GunHaftasi == gun).OrderBy(s => s.Baslangic))
        {
            var t = aralik.Baslangic;
            while (t.Add(SlotSuresi) <= aralik.Bitis && t.Add(SlotSuresi) > t)
            {
                var bas = Zaman.UtcYap(tarih, t);
                var bit = bas + SlotSuresi;
                if (bas > simdiUtc && !mesgulListe.Any(r => r.Bas < bit && bas < r.Bit) && !sonuc.Contains(bas))
                    sonuc.Add(bas);
                t = t.Add(SlotSuresi);
            }
        }
        return sonuc.OrderBy(x => x).ToList();
    }
}
