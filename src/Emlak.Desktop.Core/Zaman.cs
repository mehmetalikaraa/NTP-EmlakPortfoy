namespace Emlak.Desktop.Core;

/// <summary>API ile aynı kural: Türkiye saati sabit UTC+3. Randevu saatleri sunucuda UTC tutulur.</summary>
public static class Zaman
{
    public static readonly TimeSpan Ofset = TimeSpan.FromHours(3);
    public static DateTime YerelDen(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(Ofset);
    public static DateTime UtcYap(DateTime yerel) => DateTime.SpecifyKind(yerel - Ofset, DateTimeKind.Utc);
    public static DateOnly YerelTarih(DateTime utc) => DateOnly.FromDateTime(YerelDen(utc));
}
