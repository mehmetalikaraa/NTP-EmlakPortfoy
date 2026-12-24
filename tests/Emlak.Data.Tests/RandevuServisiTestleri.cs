using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Data.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Tests;

public class RandevuServisiTestleri : VeritabaniTestiTabani
{
    public RandevuServisiTestleri(VeritabaniFixture vt) : base(vt) { }

    /// <summary>Bugünden en az 3 gün sonraki bir Salı, yerel 10:00 -> UTC.</summary>
    private static DateTime GelecekSali(int saat = 10, int dakika = 0)
    {
        var t = Zaman.YerelTarih(DateTime.UtcNow).AddDays(3);
        while (t.DayOfWeek != DayOfWeek.Tuesday) t = t.AddDays(1);
        return Zaman.UtcYap(t, new TimeOnly(saat, dakika));
    }

    private async Task<Ilan> IlanAsync() => await Kapsam.Ilanlar.OlusturAsync(YeniIlan());

    private static RandevuEkleDto Ekle(int ilanId, DateTime bas, DateTime? bit = null) => new()
    { IlanId = ilanId, TalepEdenAd = "Ali Veli", TalepEdenTelefon = "0555 111 22 33", Baslangic = bas, Bitis = bit };

    [Fact]
    public async Task ElleEkle_Onayli_Olusur_VarsayilanSure30Dk()
    {
        var ilan = await IlanAsync();
        var bas = GelecekSali();
        var r = await Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas));
        Assert.Equal(RandevuDurumu.Onaylandi, r.Durum);
        Assert.Equal(bas.AddMinutes(30), r.Bitis);
    }

    [Fact]
    public async Task CakisanRandevu_Engellenir()
    {
        var ilan = await IlanAsync();
        var bas = GelecekSali();
        await Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas));

        // Aynı saat, kısmi örtüşme ve kapsayan aralık çakışır.
        await Assert.ThrowsAsync<CakismaHatasi>(() => Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas)));
        await Assert.ThrowsAsync<CakismaHatasi>(() => Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas.AddMinutes(15))));
        var h = await Assert.ThrowsAsync<CakismaHatasi>(() => Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas.AddMinutes(-30), bas.AddMinutes(90))));
        Assert.Equal("Bu saat aralığında başka bir randevu var.", h.Message);

        // Hemen ardından başlayan randevu çakışmaz.
        var sonraki = await Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas.AddMinutes(30)));
        Assert.Equal(RandevuDurumu.Onaylandi, sonraki.Durum);
    }

    [Fact]
    public async Task Repository_CakisanVarMi_HaricIdVeIptalDikkateAlinir()
    {
        var ilan = await IlanAsync();
        var bas = GelecekSali();
        var r = await Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas));
        var repo = new RandevuRepository(Kapsam.Db);

        Assert.True(await repo.CakisanVarMiAsync(ilan.EmlakciId, bas, bas.AddMinutes(30)));
        Assert.False(await repo.CakisanVarMiAsync(ilan.EmlakciId, bas, bas.AddMinutes(30), r.Id));
        Assert.False(await repo.CakisanVarMiAsync(ilan.EmlakciId, bas.AddMinutes(30), bas.AddMinutes(60)));

        await Kapsam.Randevular.IptalAsync(r.Id);
        Assert.False(await repo.CakisanVarMiAsync(ilan.EmlakciId, bas, bas.AddMinutes(30)));
    }

    [Fact]
    public async Task Talep_Bekliyor_OlurVeSlotuKapatir_CakisaniReddeder()
    {
        var ilan = await IlanAsync();
        var bas = GelecekSali();
        var r = await Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, " Ayşe ", "0532 000 00 00", bas);
        Assert.Equal(RandevuDurumu.Bekliyor, r.Durum);
        Assert.Equal("Ayşe", r.TalepEdenAd);

        var bos = await Kapsam.Randevular.BosSlotlarAsync(Zaman.YerelTarih(bas));
        Assert.DoesNotContain(bas, bos);
        Assert.Contains(bas.AddMinutes(30), bos);

        var h = await Assert.ThrowsAsync<CakismaHatasi>(() => Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "Başka", "0532 111 11 11", bas));
        Assert.Contains("başka biri", h.Message);
    }

    [Fact]
    public async Task Talep_GecersizSlotVeIlan_DogrulamaVeBulunamadiHatasi()
    {
        var ilan = await IlanAsync();
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "A", "123", GelecekSali(3))); // mesai dışı
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "A", "123", GelecekSali(10, 10))); // hizasız
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, " ", "123", GelecekSali()));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Randevular.TalepOlusturAsync("yokkod", "A", "123", GelecekSali()));

        await Kapsam.Ilanlar.DurumDegistirAsync(ilan.Id, IlanDurumu.Satildi);
        await Assert.ThrowsAsync<GecersizIslemHatasi>(() => Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "A", "123", GelecekSali()));
    }

    [Fact]
    public async Task OnaylaReddet_DurumGecisleri()
    {
        var ilan = await IlanAsync();
        var a = await Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "A", "1234567", GelecekSali());
        var b = await Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "B", "1234567", GelecekSali(11));

        Assert.Equal(RandevuDurumu.Onaylandi, (await Kapsam.Randevular.OnaylaAsync(a.Id)).Durum);
        Assert.Equal(RandevuDurumu.Reddedildi, (await Kapsam.Randevular.ReddetAsync(b.Id)).Durum);

        await Assert.ThrowsAsync<GecersizIslemHatasi>(() => Kapsam.Randevular.OnaylaAsync(b.Id));   // reddedilmiş
        await Assert.ThrowsAsync<GecersizIslemHatasi>(() => Kapsam.Randevular.ReddetAsync(a.Id));   // onaylanmış
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Randevular.OnaylaAsync(12345));

        // Reddedilen slot yeniden alınabilir.
        var yeni = await Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "C", "1234567", GelecekSali(11));
        Assert.Equal(RandevuDurumu.Bekliyor, yeni.Durum);
    }

    [Fact]
    public async Task IlanSatilinca_AcikRandevularIptalOlur_ReddedilenVeBaskaIlanKalir()
    {
        var ilan = await IlanAsync();
        var baskaIlan = await IlanAsync();
        var onayli = await Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, GelecekSali()) with { Not = "Kapıda buluşma" });
        var bekleyen = await Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "A", "1234567", GelecekSali(11));
        var red = await Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "B", "1234567", GelecekSali(12));
        await Kapsam.Randevular.ReddetAsync(red.Id);
        var baska = await Kapsam.Randevular.ElleEkleAsync(Ekle(baskaIlan.Id, GelecekSali(13)));
        Assert.Equal(new IlanRandevuOzeti(2, 3), await Kapsam.Ilanlar.RandevuOzetiAsync(ilan.Id));

        await Kapsam.Ilanlar.DurumDegistirAsync(ilan.Id, IlanDurumu.Pasif); // pasif ilanın randevusu durur
        Assert.Equal(2, (await Kapsam.Ilanlar.RandevuOzetiAsync(ilan.Id)).Acik);
        await Kapsam.Ilanlar.DurumDegistirAsync(ilan.Id, IlanDurumu.Satildi);

        using var k = Vt.Fabrika.Olustur();
        var hepsi = (await k.Randevular.ListeleAsync()).ToDictionary(r => r.Id);
        Assert.Equal(RandevuDurumu.Iptal, hepsi[onayli.Id].Durum);
        Assert.StartsWith("Kapıda buluşma", hepsi[onayli.Id].Not);
        Assert.Contains("satıldığı için", hepsi[onayli.Id].Not);
        Assert.Equal(RandevuDurumu.Iptal, hepsi[bekleyen.Id].Durum);
        Assert.Equal(RandevuDurumu.Reddedildi, hepsi[red.Id].Durum);
        Assert.Equal(RandevuDurumu.Onaylandi, hepsi[baska.Id].Durum);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => k.Randevular.ElleEkleAsync(Ekle(ilan.Id, GelecekSali())));
    }

    [Fact]
    public async Task RandevusuOlanIlan_OnaysizSilinmez()
    {
        var ilan = await IlanAsync();
        await Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, GelecekSali()));
        var h = await Assert.ThrowsAsync<GecersizIslemHatasi>(() => Kapsam.Ilanlar.SilAsync(ilan.Id));
        Assert.Contains("1 randevu", h.Message);
        await Kapsam.Ilanlar.SilAsync(ilan.Id, randevularlaBirlikte: true);
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Ilanlar.GetirAsync(ilan.Id));
    }

    [Fact]
    public async Task TarihiGecenTalep_BekleyenSayilmaz_Onaylanamaz()
    {
        var ilan = await IlanAsync();
        var bas = DateTime.UtcNow.AddDays(-1);
        var r = new Randevu { EmlakciId = ilan.EmlakciId, IlanId = ilan.Id, TalepEdenAd = "A", TalepEdenTelefon = "1234567", Baslangic = bas, Bitis = bas.AddMinutes(30) };
        Kapsam.Db.Randevular.Add(r);
        await Kapsam.Db.SaveChangesAsync();

        Assert.Equal(0, (await Kapsam.Panel.GetirAsync()).BekleyenRandevuSayisi);
        var h = await Assert.ThrowsAsync<GecersizIslemHatasi>(() => Kapsam.Randevular.OnaylaAsync(r.Id));
        Assert.Contains("süresi geçmiş", h.Message);
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas)));
    }

    [Fact]
    public async Task IkiYerdenAyniTalep_IkinciKararCakismaVerir()
    {
        var ilan = await IlanAsync();
        var id = (await Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "A", "1234567", GelecekSali())).Id;
        using var a = Vt.Fabrika.Olustur();
        using var b = Vt.Fabrika.Olustur();
        var eski = await a.Db.Randevular.SingleAsync(r => r.Id == id); // a eski hâli okudu
        await b.Randevular.OnaylaAsync(id);
        eski.Durum = RandevuDurumu.Reddedildi;
        await Assert.ThrowsAsync<CakismaHatasi>(() => a.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task Liste_DurumVeTarihFiltresi()
    {
        var ilan = await IlanAsync();
        var bas = GelecekSali();
        await Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas));
        await Kapsam.Randevular.TalepOlusturAsync(ilan.HerkeseAcikKod, "A", "1234567", bas.AddHours(2));

        Assert.Equal(2, (await Kapsam.Randevular.ListeleAsync(null, Zaman.YerelTarih(bas))).Count);
        Assert.Single(await Kapsam.Randevular.ListeleAsync(RandevuDurumu.Bekliyor, Zaman.YerelTarih(bas)));
        Assert.Empty(await Kapsam.Randevular.ListeleAsync(null, Zaman.YerelTarih(bas).AddDays(1)));
    }

    [Fact]
    public async Task ElleEkle_Dogrulama()
    {
        var ilan = await IlanAsync();
        var bas = GelecekSali();
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.ElleEkleAsync(Ekle(9999, bas)));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas, bas.AddMinutes(-5))));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas) with { TalepEdenAd = "" }));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.ElleEkleAsync(Ekle(ilan.Id, bas) with { MusteriId = 4242 }));
    }

    [Fact]
    public async Task MusaitSaatler_Kaydet_VeGecersizleriReddet()
    {
        await Kapsam.Randevular.MusaitSaatleriKaydetAsync(new[] { new MusaitSaatDto(1, new TimeOnly(9, 0), new TimeOnly(12, 0)) });
        var l = await Kapsam.Randevular.MusaitSaatleriGetirAsync();
        Assert.Single(l);

        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.MusaitSaatleriKaydetAsync(new[] { new MusaitSaatDto(9, new TimeOnly(9, 0), new TimeOnly(12, 0)) }));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Randevular.MusaitSaatleriKaydetAsync(new[]
        {
            new MusaitSaatDto(1, new TimeOnly(9, 0), new TimeOnly(12, 0)), new MusaitSaatDto(1, new TimeOnly(11, 0), new TimeOnly(14, 0))
        }));
        Assert.Single(await Kapsam.Randevular.MusaitSaatleriGetirAsync()); // geçersiz istek mevcut kaydı bozmadı
    }
}
