using Emlak.Data.Models;
using Emlak.Data.Services;

namespace Emlak.Api.Tests;

public class SlotServisiTests
{
    private static readonly DateOnly Pazartesi = new(2026, 12, 14); // Pazartesi
    private static readonly List<MusaitSaat> Saatler = new() { new() { GunHaftasi = 1, Baslangic = new(9, 0), Bitis = new(12, 0) } };
    private static readonly DateTime Gecmis = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Calisma_saatinden_30dk_slot_uretir_ve_utc_ye_cevirir()
    {
        var s = SlotServisi.BosSlotlar(Pazartesi, Saatler, Array.Empty<(DateTime, DateTime)>(), Gecmis);
        Assert.Equal(6, s.Count);
        Assert.Equal(new DateTime(2026, 12, 14, 6, 0, 0, DateTimeKind.Utc), s[0]); // 09:00 TR = 06:00 UTC
        Assert.Equal(new DateTime(2026, 12, 14, 8, 30, 0, DateTimeKind.Utc), s[^1]); // 11:30 TR
    }

    [Fact]
    public void Calisma_gunu_olmayan_gun_bos()
    {
        var pazar = new DateOnly(2026, 12, 13);
        Assert.Empty(SlotServisi.BosSlotlar(pazar, Saatler, Array.Empty<(DateTime, DateTime)>(), Gecmis));
    }

    [Fact]
    public void Dolu_ve_gecmis_slotlar_cikarilir()
    {
        var mesgul = new[] { (new DateTime(2026, 12, 14, 6, 30, 0, DateTimeKind.Utc), new DateTime(2026, 12, 14, 7, 0, 0, DateTimeKind.Utc)) };
        var simdi = new DateTime(2026, 12, 14, 7, 10, 0, DateTimeKind.Utc); // 10:10 TR
        var s = SlotServisi.BosSlotlar(Pazartesi, Saatler, mesgul, simdi);
        Assert.Equal(new[] { 7, 8, 8 }, s.Select(x => x.Hour));              // 07:30, 08:00, 08:30 UTC
        Assert.DoesNotContain(new DateTime(2026, 12, 14, 6, 30, 0, DateTimeKind.Utc), s);
    }

    [Fact]
    public void Bitisi_slota_sigmayan_aralik_kirpilir()
    {
        var saat = new List<MusaitSaat> { new() { GunHaftasi = 1, Baslangic = new(9, 0), Bitis = new(10, 15) } };
        Assert.Equal(2, SlotServisi.BosSlotlar(Pazartesi, saat, Array.Empty<(DateTime, DateTime)>(), Gecmis).Count);
    }
}
