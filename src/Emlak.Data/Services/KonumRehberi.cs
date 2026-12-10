using System.Globalization;

namespace Emlak.Data.Services;

/// <summary>
/// İl / ilçe / mahalle adından yaklaşık harita konumu bulur. Haritayı ilk açılışta doğru yere getirmek ve
/// konumu girilmemiş eski ilanlara başlangıç konumu vermek için kullanılır (kesin adres değildir).
/// </summary>
public static class KonumRehberi
{
    /// <summary>Türkiye'nin ortası: harita ilk açıldığında buraya bakar.</summary>
    public const double TurkiyeEnlem = 39.0, TurkiyeBoylam = 35.2;

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    // 81 il merkezi (yaklaşık)
    private static readonly Dictionary<string, (double Enlem, double Boylam)> Iller = Sozluk(new (string, double, double)[]
    {
        ("Adana", 37.00, 35.32), ("Adıyaman", 37.76, 38.28), ("Afyonkarahisar", 38.76, 30.54), ("Ağrı", 39.72, 43.05),
        ("Amasya", 40.65, 35.83), ("Ankara", 39.93, 32.86), ("Antalya", 36.90, 30.70), ("Artvin", 41.18, 41.82),
        ("Aydın", 37.85, 27.84), ("Balıkesir", 39.65, 27.88), ("Bilecik", 40.14, 29.98), ("Bingöl", 38.88, 40.50),
        ("Bitlis", 38.40, 42.11), ("Bolu", 40.74, 31.61), ("Burdur", 37.72, 30.29), ("Bursa", 40.19, 29.06),
        ("Çanakkale", 40.15, 26.41), ("Çankırı", 40.60, 33.62), ("Çorum", 40.55, 34.95), ("Denizli", 37.78, 29.09),
        ("Diyarbakır", 37.91, 40.24), ("Edirne", 41.68, 26.56), ("Elazığ", 38.68, 39.22), ("Erzincan", 39.75, 39.49),
        ("Erzurum", 39.90, 41.27), ("Eskişehir", 39.78, 30.52), ("Gaziantep", 37.07, 37.38), ("Giresun", 40.91, 38.39),
        ("Gümüşhane", 40.46, 39.48), ("Hakkari", 37.58, 43.74), ("Hatay", 36.20, 36.16), ("Isparta", 37.76, 30.55),
        ("Mersin", 36.81, 34.64), ("İstanbul", 41.01, 28.98), ("İzmir", 38.42, 27.14), ("Kars", 40.60, 43.10),
        ("Kastamonu", 41.38, 33.78), ("Kayseri", 38.73, 35.49), ("Kırklareli", 41.73, 27.22), ("Kırşehir", 39.15, 34.16),
        ("Kocaeli", 40.77, 29.92), ("Konya", 37.87, 32.48), ("Kütahya", 39.42, 29.98), ("Malatya", 38.35, 38.31),
        ("Manisa", 38.61, 27.43), ("Kahramanmaraş", 37.58, 36.94), ("Mardin", 37.31, 40.74), ("Muğla", 37.22, 28.36),
        ("Muş", 38.75, 41.51), ("Nevşehir", 38.62, 34.72), ("Niğde", 37.97, 34.68), ("Ordu", 40.98, 37.88),
        ("Rize", 41.03, 40.52), ("Sakarya", 40.76, 30.40), ("Samsun", 41.29, 36.33), ("Siirt", 37.93, 41.94),
        ("Sinop", 42.03, 35.15), ("Sivas", 39.75, 37.02), ("Tekirdağ", 40.98, 27.51), ("Tokat", 40.31, 36.55),
        ("Trabzon", 41.00, 39.72), ("Tunceli", 39.11, 39.55), ("Şanlıurfa", 37.16, 38.79), ("Uşak", 38.68, 29.41),
        ("Van", 38.49, 43.38), ("Yozgat", 39.82, 34.81), ("Zonguldak", 41.45, 31.79), ("Aksaray", 38.37, 34.03),
        ("Bayburt", 40.26, 40.23), ("Karaman", 37.18, 33.22), ("Kırıkkale", 39.85, 33.51), ("Batman", 37.88, 41.13),
        ("Şırnak", 37.52, 42.46), ("Bartın", 41.63, 32.34), ("Ardahan", 41.11, 42.70), ("Iğdır", 39.92, 44.04),
        ("Yalova", 40.65, 29.27), ("Karabük", 41.20, 32.62), ("Kilis", 36.72, 37.12), ("Osmaniye", 37.07, 36.25),
        ("Düzce", 40.84, 31.16),
    });

    // Sık kullanılan ilçeler ve örnek verideki mahalleler ("İl|İlçe" ya da "İl|İlçe|Mahalle")
    private static readonly Dictionary<string, (double Enlem, double Boylam)> Yerler = Sozluk(new (string, double, double)[]
    {
        ("İstanbul|Kadıköy", 40.990, 29.030), ("İstanbul|Kadıköy|Caddebostan", 40.966, 29.062), ("İstanbul|Kadıköy|Moda", 40.982, 29.026),
        ("İstanbul|Beşiktaş", 41.043, 29.007), ("İstanbul|Beşiktaş|Levent", 41.080, 29.011),
        ("İstanbul|Üsküdar", 41.023, 29.015), ("İstanbul|Üsküdar|Acıbadem", 41.004, 29.044),
        ("İstanbul|Şişli", 41.060, 28.987), ("İstanbul|Şişli|Mecidiyeköy", 41.067, 28.996),
        ("İstanbul|Maltepe", 40.935, 29.131), ("İstanbul|Maltepe|Cevizli", 40.916, 29.155),
        ("İstanbul|Ataşehir", 40.984, 29.107), ("İstanbul|Bakırköy", 40.980, 28.873), ("İstanbul|Beylikdüzü", 40.982, 28.640),
        ("İstanbul|Fatih", 41.019, 28.940), ("İstanbul|Sarıyer", 41.167, 29.050), ("İstanbul|Pendik", 40.877, 29.235),
        ("Ankara|Çankaya", 39.900, 32.860), ("Ankara|Çankaya|Çayyolu", 39.884, 32.684), ("Ankara|Çankaya|Kızılay", 39.920, 32.854),
        ("Ankara|Keçiören", 39.980, 32.865), ("Ankara|Keçiören|Etlik", 39.966, 32.842),
        ("Ankara|Yenimahalle", 39.970, 32.810), ("Ankara|Yenimahalle|Batıkent", 39.968, 32.730),
        ("Ankara|Etimesgut", 39.948, 32.665), ("Ankara|Mamak", 39.925, 32.912),
        ("İzmir|Bornova", 38.468, 27.220), ("İzmir|Bornova|Kazımdirik", 38.458, 27.212),
        ("İzmir|Karşıyaka", 38.460, 27.110), ("İzmir|Karşıyaka|Bostanlı", 38.457, 27.096),
        ("İzmir|Konak", 38.419, 27.129), ("İzmir|Konak|Alsancak", 38.437, 27.143),
        ("İzmir|Çeşme", 38.323, 26.304), ("İzmir|Çeşme|Alaçatı", 38.282, 26.375),
        ("İzmir|Menderes", 38.253, 27.134), ("İzmir|Menderes|Gümüldür", 38.072, 27.005),
        ("İzmir|Buca", 38.388, 27.175), ("İzmir|Bayraklı", 38.462, 27.165),
    });

    private static Dictionary<string, (double, double)> Sozluk((string Ad, double Enlem, double Boylam)[] satirlar) =>
        satirlar.ToDictionary(s => Anahtar(s.Ad.Split('|')), s => (s.Enlem, s.Boylam));

    private static string Anahtar(params string?[] parcalar) =>
        string.Join("|", parcalar.Select(p => (p ?? "").Trim().ToLower(Tr)));

    /// <summary>
    /// En ayrıntılı bilinen konumu döndürür (mahalle &gt; ilçe &gt; il); hiçbiri bilinmiyorsa null.
    /// Ayrıntı: 3 mahalle, 2 ilçe, 1 il.
    /// </summary>
    public static (double Enlem, double Boylam, int Ayrinti)? Bul(string? il, string? ilce = null, string? mahalle = null)
    {
        if (string.IsNullOrWhiteSpace(il)) return null;
        if (!string.IsNullOrWhiteSpace(ilce))
        {
            if (!string.IsNullOrWhiteSpace(mahalle) && Yerler.TryGetValue(Anahtar(il, ilce, mahalle), out var m)) return (m.Enlem, m.Boylam, 3);
            if (Yerler.TryGetValue(Anahtar(il, ilce), out var c)) return (c.Enlem, c.Boylam, 2);
        }
        return Iller.TryGetValue(Anahtar(il), out var i) ? (i.Enlem, i.Boylam, 1) : null;
    }

    /// <summary>
    /// Konumu olmayan bir ilana başlangıç konumu: bilinen en yakın merkez + aynı yerdeki ilanlar üst üste
    /// binmesin diye sayıya bağlı küçük (birkaç yüz metrelik) sabit kaydırma. İl bile bilinmiyorsa null.
    /// </summary>
    public static (double Enlem, double Boylam)? Tahmin(string? il, string? ilce, string? mahalle, int tohum)
    {
        if (Bul(il, ilce, mahalle) is not { } k) return null;
        var aci = tohum * 2.39996; // altın açı: noktalar çevreye düzgün dağılır
        var yaricap = k.Ayrinti == 1 ? 0.03 : 0.004 + 0.0015 * (tohum % 4);
        return (Math.Round(k.Enlem + yaricap * Math.Sin(aci), 6), Math.Round(k.Boylam + yaricap * 1.3 * Math.Cos(aci), 6));
    }
}
