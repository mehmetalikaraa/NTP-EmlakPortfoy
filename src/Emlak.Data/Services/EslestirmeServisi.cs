using System.Text;
using Emlak.Data.Models;
using Emlak.Shared;

namespace Emlak.Data.Services;

/// <summary>
/// Müşteri kriterleri ile ilan arasındaki uyum puanı (0-100). Saf sınıf: veritabanına dokunmaz.
/// Ağırlıklar: fiyat 35, il/ilçe 25, oda 20, m2 20. Tür ve emlak tipi zorunlu (uyuşmazsa 0). Aktif olmayan ilan 0.
/// Fiyatı en yüksek bütçeyi <see cref="ButceAsimSiniri"/> oranından fazla aşan ilan, diğer kriterler uysa da önerilmez (0).
/// Kriter girilmemişse o bileşen tam puan alır. Aralık dışı değerler %10'luk toleransta kısmi puan alır.
/// </summary>
public class EslestirmeServisi
{
    public const int FiyatAgirlik = 35, KonumAgirlik = 25, OdaAgirlik = 20, M2Agirlik = 20;
    public const double Tolerans = 0.10;
    /// <summary>Bütçe en çok bu oranda aşılabilir; fazlası elenir.</summary>
    public const decimal ButceAsimSiniri = 0.25m;
    /// <summary>Eşleşen listelerinde varsayılan alt uyum eşiği (%).</summary>
    public const int VarsayilanEsik = 40;

    public int Puanla(Musteri m, Ilan i)
    {
        if (i.Durum != IlanDurumu.Aktif) return 0;
        if (m.ArananTur is { } tur && tur != i.Tur) return 0;
        if (m.ArananTip is { } tip && tip != i.Tip) return 0;
        if (m.MaxFiyat is { } enCok && i.Fiyat > enCok * (1 + ButceAsimSiniri)) return 0;

        double toplam =
            FiyatAgirlik * AralikOrani(i.Fiyat, m.MinFiyat, m.MaxFiyat) +
            KonumAgirlik * KonumOrani(m, i) +
            OdaAgirlik * OdaOrani(i.Oda, m.MinOda, m.MaxOda) +
            M2Agirlik * AralikOrani(i.M2, m.MinM2, m.MaxM2);
        return (int)Math.Round(Math.Clamp(toplam, 0, 100), MidpointRounding.AwayFromZero);
    }

    /// <summary>Aralık içinde 1.0; %10 tolerans içinde 1.0 -> 0.5 doğrusal azalır; daha fazlası 0.</summary>
    internal static double AralikOrani(decimal? deger, decimal? min, decimal? max)
    {
        if (min is null && max is null) return 1;
        if (deger is null) return 0;
        decimal sapma = 0, taban = 0;
        if (max is { } mx && deger > mx) { sapma = deger.Value - mx; taban = mx; }
        else if (min is { } mn && deger < mn) { sapma = mn - deger.Value; taban = mn; }
        else return 1;
        if (taban <= 0) return 0;
        double oran = (double)(sapma / taban);
        if (oran > Tolerans) return 0;
        return 1 - 0.5 * (oran / Tolerans);
    }

    internal static double AralikOrani(int? deger, int? min, int? max) =>
        AralikOrani(deger is null ? null : (decimal)deger.Value, min is null ? null : (decimal)min.Value, max is null ? null : (decimal)max.Value);

    /// <summary>Oda sayısı için sapma 1 ise yarım puan, fazlası 0.</summary>
    internal static double OdaOrani(int? oda, int? min, int? max)
    {
        if (min is null && max is null) return 1;
        if (oda is null) return 0;
        int sapma = 0;
        if (max is { } mx && oda > mx) sapma = oda.Value - mx;
        else if (min is { } mn && oda < mn) sapma = mn - oda.Value;
        return sapma switch { 0 => 1, 1 => 0.5, _ => 0 };
    }

    internal static double KonumOrani(Musteri m, Ilan i)
    {
        if (string.IsNullOrWhiteSpace(m.ArananIl)) return string.IsNullOrWhiteSpace(m.ArananIlce) ? 1 : (AyniMi(m.ArananIlce, i.Ilce) ? 1 : 0);
        if (!AyniMi(m.ArananIl, i.Il)) return 0;
        if (string.IsNullOrWhiteSpace(m.ArananIlce)) return 1;
        return AyniMi(m.ArananIlce, i.Ilce) ? 1 : 0.5;
    }

    /// <summary>Türkçe karakterleri ve büyük/küçük harfi yok sayan karşılaştırma (ICU'ya bağımlı değil).</summary>
    internal static bool AyniMi(string? a, string? b) => Normalize(a) == Normalize(b);

    public static string Normalize(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var sb = new StringBuilder(s.Length);
        foreach (var c in s.Trim())
            sb.Append(c switch
            {
                'İ' or 'I' or 'ı' or 'i' => 'i',
                'Ş' or 'ş' => 's',
                'Ğ' or 'ğ' => 'g',
                'Ü' or 'ü' => 'u',
                'Ö' or 'ö' => 'o',
                'Ç' or 'ç' => 'c',
                _ => char.ToLowerInvariant(c)
            });
        return sb.ToString();
    }
}
