using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Data.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Tests;

/// <summary>
/// Birden çok emlakçı: ilanlar herkese görünür ama yalnızca sahibi değiştirebilir; müşteri, ev sahibi, randevu,
/// portföy ve çalışma saatleri emlakçıya özeldir.
/// </summary>
public class CokluEmlakciTestleri : VeritabaniTestiTabani
{
    public CokluEmlakciTestleri(VeritabaniFixture vt) : base(vt) { }

    /// <summary>İkinci emlakçı adına çalışan ayrı bir servis kapsamı.</summary>
    private async Task<ServisKapsami> IkinciEmlakciAsync()
    {
        var k = await Vt.EmlakciAcAsync("emlakci2", "İkinci Emlakçı");
        var onceki = Vt.Fabrika.AktifEmlakciId;
        Vt.Fabrika.AktifEmlakciId = k.Id;
        try { return Vt.Fabrika.Olustur(); }
        finally { Vt.Fabrika.AktifEmlakciId = onceki; }
    }

    private static DateTime GelecekSali(int saat = 10)
    {
        var t = Zaman.YerelTarih(DateTime.UtcNow).AddDays(3);
        while (t.DayOfWeek != DayOfWeek.Tuesday) t = t.AddDays(1);
        return Zaman.UtcYap(t, new TimeOnly(saat, 0));
    }

    [Fact]
    public async Task Ilan_HerkeseGorunur_AmaYalnizcaSahibiDegistirir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Birincinin ilanı"));
        Assert.Equal(Vt.Fabrika.AktifEmlakciId, ilan.EmlakciId);

        using var ikinci = await IkinciEmlakciAsync();
        var gorunen = await ikinci.Ilanlar.GetirAsync(ilan.Id);
        Assert.Equal("Birinci Emlakçı", gorunen.Emlakci?.AdSoyad);
        Assert.NotNull(gorunen.Emlakci?.Telefon);

        await Assert.ThrowsAsync<YetkiHatasi>(() => ikinci.Ilanlar.GuncelleAsync(ilan.Id, YeniIlan("Ele geçirildi")));
        await Assert.ThrowsAsync<YetkiHatasi>(() => ikinci.Ilanlar.DurumDegistirAsync(ilan.Id, IlanDurumu.Pasif));
        await Assert.ThrowsAsync<YetkiHatasi>(() => ikinci.Ilanlar.SilAsync(ilan.Id));

        using var kontrol = Vt.Fabrika.Olustur();
        var son = await kontrol.Ilanlar.GetirAsync(ilan.Id);
        Assert.Equal("Birincinin ilanı", son.Baslik);
        Assert.Equal(IlanDurumu.Aktif, son.Durum);
    }

    [Fact]
    public async Task IlanlarimFiltresi_YalnizcaKendiIlanlariniDondurur()
    {
        await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Benim 1"));
        await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Benim 2"));
        using var ikinci = await IkinciEmlakciAsync();
        await ikinci.Ilanlar.OlusturAsync(YeniIlan("Onun"));

        var hepsi = await Kapsam.Ilanlar.ListeleAsync(new IlanFiltre());
        Assert.Equal(3, hepsi.Toplam);
        var benimkiler = await Kapsam.Ilanlar.ListeleAsync(new IlanFiltre { EmlakciId = Kapsam.AktifEmlakciId });
        Assert.Equal(2, benimkiler.Toplam);
        Assert.All(benimkiler.Ogeler, i => Assert.StartsWith("Benim", i.Baslik));
    }

    [Fact]
    public async Task BaskasininIlaninaFotografEklenemez()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        using var ikinci = await IkinciEmlakciAsync();
        ikinci.Db.IlanFotograflari.Add(new IlanFotografi { IlanId = ilan.Id, DosyaYolu = "x.jpg" });
        await Assert.ThrowsAsync<YetkiHatasi>(() => ikinci.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task MusteriVeEvSahibi_EmlakciyaOzeldir()
    {
        var m = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "Gizli Müşteri" });
        var e = await Kapsam.EvSahipleri.OlusturAsync(new EvSahibiDto { AdSoyad = "Gizli Ev Sahibi" });

        using var ikinci = await IkinciEmlakciAsync();
        Assert.Empty(await ikinci.Musteriler.ListeleAsync());
        Assert.Empty(await ikinci.EvSahipleri.ListeleAsync());
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => ikinci.Musteriler.GetirAsync(m.Id));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => ikinci.Musteriler.SilAsync(m.Id));
        // Başkasının ev sahibi ilana bağlanamaz.
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => ikinci.Ilanlar.OlusturAsync(YeniIlan() with { EvSahibiId = e.Id }));

        Assert.Single(await Kapsam.Musteriler.ListeleAsync());
    }

    [Fact]
    public async Task BaskasininIlaninin_EvSahibiGorunmez()
    {
        var e = await Kapsam.EvSahipleri.OlusturAsync(new EvSahibiDto { AdSoyad = "Gizli Ev Sahibi" });
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan() with { EvSahibiId = e.Id });
        using var ikinci = await IkinciEmlakciAsync();
        var gorunen = await ikinci.Db.Ilanlar.Include(i => i.EvSahibi).FirstAsync(i => i.Id == ilan.Id);
        Assert.Null(gorunen.EvSahibi);
    }

    [Fact]
    public async Task Talep_IlanSahibineGider_RandevularOzeldir_CakismaEmlakciBazlidir()
    {
        var benimIlan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Benim"));
        using var ikinci = await IkinciEmlakciAsync();
        var onunIlan = await ikinci.Ilanlar.OlusturAsync(YeniIlan("Onun"));
        var bas = GelecekSali();

        // Herkese açık siteden (oturumsuz kapsam) iki ilana aynı saate talep: farklı emlakçılar olduğu için ikisi de alınır.
        var ben = Vt.Fabrika.AktifEmlakciId;
        Vt.Fabrika.AktifEmlakciId = null;
        using (var genel = Vt.Fabrika.Olustur())
        {
            var r1 = await genel.Randevular.TalepOlusturAsync(benimIlan.HerkeseAcikKod, "Ayşe", "0532 000 00 01", bas);
            var r2 = await genel.Randevular.TalepOlusturAsync(onunIlan.HerkeseAcikKod, "Mehmet", "0532 000 00 02", bas);
            Assert.Equal(benimIlan.EmlakciId, r1.EmlakciId);
            Assert.Equal(onunIlan.EmlakciId, r2.EmlakciId);
            // Aynı emlakçıya aynı saate ikinci talep çakışır.
            await Assert.ThrowsAsync<CakismaHatasi>(() => genel.Randevular.TalepOlusturAsync(benimIlan.HerkeseAcikKod, "Can", "0532 000 00 03", bas));
        }
        Vt.Fabrika.AktifEmlakciId = ben;

        var benimkiler = await Kapsam.Randevular.ListeleAsync();
        var onunkiler = await ikinci.Randevular.ListeleAsync();
        Assert.Equal("Ayşe", Assert.Single(benimkiler).TalepEdenAd);
        Assert.Equal("Mehmet", Assert.Single(onunkiler).TalepEdenAd);
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => ikinci.Randevular.OnaylaAsync(benimkiler[0].Id));
    }

    [Fact]
    public async Task BaskasininIlaninaElleRandevuEklenemez()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        using var ikinci = await IkinciEmlakciAsync();
        await Assert.ThrowsAsync<YetkiHatasi>(() => ikinci.Randevular.ElleEkleAsync(new RandevuEkleDto
        { IlanId = ilan.Id, TalepEdenAd = "X", TalepEdenTelefon = "0555 111 22 33", Baslangic = GelecekSali() }));
    }

    [Fact]
    public async Task CalismaSaatleri_EmlakciyaOzeldir()
    {
        using var ikinci = await IkinciEmlakciAsync();
        await ikinci.Randevular.MusaitSaatleriKaydetAsync(new[] { new MusaitSaatDto(2, new TimeOnly(13, 0), new TimeOnly(14, 0)) });

        Assert.Single(await ikinci.Randevular.MusaitSaatleriGetirAsync());
        Assert.Equal(6, (await Kapsam.Randevular.MusaitSaatleriGetirAsync()).Count); // birincinin varsayılan saatleri duruyor
        var bosOnun = await ikinci.Randevular.BosSlotlarAsync(Zaman.YerelTarih(GelecekSali()));
        Assert.Equal(2, bosOnun.Count); // 13:00 ve 13:30
    }

    [Fact]
    public async Task Panel_EmlakciyaOzeldir()
    {
        await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "M" });
        using var ikinci = await IkinciEmlakciAsync();
        var panel = await ikinci.Panel.GetirAsync();
        Assert.Equal(0, panel.AktifIlanSayisi);
        Assert.Equal(0, panel.MusteriSayisi);
        Assert.Equal(1, (await Kapsam.Panel.GetirAsync()).AktifIlanSayisi);
    }

    [Fact]
    public async Task Hesap_GirisVeKayitKurallari()
    {
        using var genel = Vt.Fabrika.ContextFactory.CreateDbContext();
        var hesap = new HesapServisi(genel);
        Assert.NotNull(await hesap.GirisAsync(" EMLAKCI1 ", "sifre123"));
        Assert.Null(await hesap.GirisAsync("emlakci1", "yanlis"));
        Assert.Null(await hesap.GirisAsync("yok", "sifre123"));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => hesap.KayitOlAsync(new KayitDto { KullaniciAdi = "Emlakci1", Sifre = "sifre123", AdSoyad = "Aynı", Telefon = "0532" }));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => hesap.KayitOlAsync(new KayitDto { KullaniciAdi = "yeni", Sifre = "123", AdSoyad = "Kısa şifre", Telefon = "0532" }));
    }

    [Fact]
    public async Task SahipsizEskiKayitlar_IlkEmlakciyaAktarilir()
    {
        // Tek emlakçılı sürümden kalmış gibi: sahipsiz ilan ve müşteri.
        using (var eski = Vt.Fabrika.ContextFactory.CreateDbContext())
        {
            await eski.Database.ExecuteSqlRawAsync("INSERT INTO musteriler (ad_soyad) VALUES ('Eski Müşteri')");
            await eski.Database.ExecuteSqlRawAsync(
                "INSERT INTO ilanlar (baslik, tur, tip, fiyat, il, ilce, herkese_acik_kod) VALUES ('Eski İlan', 'satilik', 'daire', 1000, 'İzmir', 'Konak', 'ESKI0001')");
        }
        await Vt.EmlakciAcAsync("emlakci2", "İkinci Emlakçı");

        Assert.Contains(await Kapsam.Musteriler.ListeleAsync(), m => m.AdSoyad == "Eski Müşteri");
        var eskiIlan = (await Kapsam.Ilanlar.ListeleAsync(new IlanFiltre { Metin = "Eski" })).Ogeler.Single();
        Assert.Equal(Kapsam.AktifEmlakciId, eskiIlan.EmlakciId);
    }
}
