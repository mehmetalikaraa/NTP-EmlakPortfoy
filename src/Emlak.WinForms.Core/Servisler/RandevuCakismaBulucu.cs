using Emlak.Shared;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Core.Servisler;

/// <summary>
/// Listedeki bekleyen/onaylı randevulardan zamanı çakışanları bulur (aynı emlakçı için çakışma yasaktır).
/// Veritabanı bunu zaten engeller; bu sınıf listede olası uyarıları (ör. birden çok bekleyen talebin aynı saate düşmesi) gösterir.
/// </summary>
public static class RandevuCakismaBulucu
{
    /// <summary>Çakışan randevuların kimlikleri. Bitiş = sonraki başlangıç olan ardışık randevular çakışmaz.</summary>
    public static HashSet<int> Bul(IEnumerable<RandevuSatiri> satirlar)
    {
        var sonuc = new HashSet<int>();
        var aktifler = satirlar
            .Where(r => r.DurumDeger is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi)
            .OrderBy(r => r.Baslangic).ThenBy(r => r.Id)
            .ToList();

        // Bitişi en geç olan önceki randevuyla karşılaştıran tarama: O(n log n)
        RandevuSatiri? enGecBiten = null;
        foreach (var r in aktifler)
        {
            if (enGecBiten is not null && r.Baslangic < enGecBiten.Bitis)
            {
                sonuc.Add(r.Id);
                sonuc.Add(enGecBiten.Id);
            }
            if (enGecBiten is null || r.Bitis > enGecBiten.Bitis) enGecBiten = r;
        }
        return sonuc;
    }

    /// <summary>Bulunan çakışmaları satırların Uyari alanına yazar; çakışan satır sayısını döndürür.</summary>
    public static int Isaretle(IReadOnlyCollection<RandevuSatiri> satirlar)
    {
        var idler = Bul(satirlar);
        foreach (var s in satirlar) s.Uyari = idler.Contains(s.Id) ? "Çakışma" : "";
        return idler.Count;
    }
}
