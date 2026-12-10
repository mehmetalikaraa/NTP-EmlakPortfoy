namespace Emlak.Data.Services;

/// <summary>Türkiye saati (UTC+3, yaz saati uygulaması yok). tzdata'ya bağımlı olmamak için sabit ofset.</summary>
public static class Zaman
{
    public static readonly TimeSpan Ofset = TimeSpan.FromHours(3);

    public static DateTime YerelDen(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(Ofset);

    /// <summary>Yerel tarih + saat -> UTC.</summary>
    public static DateTime UtcYap(DateOnly tarih, TimeOnly saat) =>
        DateTime.SpecifyKind(tarih.ToDateTime(saat) - Ofset, DateTimeKind.Utc);

    public static DateOnly YerelTarih(DateTime utc) => DateOnly.FromDateTime(YerelDen(utc));

    public static DateTime UtcDuzelt(DateTime d) => d.Kind switch
    {
        DateTimeKind.Utc => d,
        DateTimeKind.Local => d.ToUniversalTime(),
        _ => DateTime.SpecifyKind(d, DateTimeKind.Utc)  // Belirsiz: UTC varsayılır
    };
}
