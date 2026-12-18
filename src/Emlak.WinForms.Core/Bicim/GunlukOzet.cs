using Emlak.Shared;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Core.Bicim;

/// <summary>Uygulama açılışında gösterilen kısa randevu özeti: bekleyen talep sayısı ve bugünkü onaylı randevular.</summary>
public static class GunlukOzet
{
    /// <summary>Bugün (henüz bitmemiş) onaylı randevu yoksa null döner; özet gösterilmez.</summary>
    public static string? Olustur(IEnumerable<RandevuSatiri> satirlar, DateTime simdi)
    {
        var liste = satirlar.ToList();
        var bekleyen = liste.Count(r => r.DurumDeger == RandevuDurumu.Bekliyor);
        var bugun = liste
            .Where(r => r.DurumDeger == RandevuDurumu.Onaylandi && r.Baslangic.Date == simdi.Date && r.Bitis > simdi)
            .OrderBy(r => r.Baslangic)
            .ToList();
        if (bugun.Count == 0) return null;

        var saatler = string.Join(", ", bugun.Select(r => r.Baslangic.ToString("HH:mm")));
        var ilk = bugun[0];
        return $"{bekleyen} bekleyen talep var.\nBugün {bugun.Count} randevunuz var: {saatler}.\n" +
               $"Sıradaki: {ilk.Baslangic:HH:mm} - {ilk.TalepEden} ({KalanSure.Metin(ilk.Baslangic, simdi)}).";
    }
}
