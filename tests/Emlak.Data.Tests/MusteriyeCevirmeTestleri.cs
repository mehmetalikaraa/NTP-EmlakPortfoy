using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Tests;

/// <summary>Randevu talebinden müşteri kaydı oluşturma.</summary>
public class MusteriyeCevirmeTestleri : VeritabaniTestiTabani
{
    public MusteriyeCevirmeTestleri(VeritabaniFixture vt) : base(vt) { }

    private int _saat = 8;

    private async Task<Randevu> RandevuAsync(string ad, string telefon)
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan(tur: IlanTuru.Kiralik));
        return await Kapsam.Randevular.ElleEkleAsync(new RandevuEkleDto
        { IlanId = ilan.Id, TalepEdenAd = ad, TalepEdenTelefon = telefon, Baslangic = Zaman.UtcYap(Zaman.YerelTarih(DateTime.UtcNow).AddDays(3), new TimeOnly(_saat++, 0)) });
    }

    private async Task<int?> BagliMusteriAsync(int randevuId)
    {
        using var k = Vt.Fabrika.Olustur();
        return (await k.Db.Randevular.AsNoTracking().FirstAsync(r => r.Id == randevuId)).MusteriId;
    }

    [Fact]
    public async Task YeniKisi_IlaninKriterleriyleMusteriOlur_DigerRandevulariDaBaglanir()
    {
        var r1 = await RandevuAsync("Ayşe Kaya", "0532 111 22 33");
        var r2 = await RandevuAsync("Ayşe K.", "+905321112233");
        var baska = await RandevuAsync("Başka Kişi", "0532 999 99 99");

        var s = await Kapsam.Randevular.MusteriyeCevirAsync(r1.Id);

        Assert.True(s.Yeni);
        Assert.Equal(("Ayşe Kaya", "0532 111 22 33", IlanTuru.Kiralik, "İstanbul", "Kadıköy"),
            (s.Musteri.AdSoyad, s.Musteri.Telefon!, s.Musteri.ArananTur!.Value, s.Musteri.ArananIl!, s.Musteri.ArananIlce!));
        Assert.Equal(s.Musteri.Id, await BagliMusteriAsync(r1.Id));
        Assert.Equal(s.Musteri.Id, await BagliMusteriAsync(r2.Id));
        Assert.Null(await BagliMusteriAsync(baska.Id));
    }

    [Fact]
    public async Task AyniTelefonluMusteri_YenidenKullanilir()
    {
        var kayitli = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "Ayşe Kaya (eski)", Telefon = "+90 532 111 22 33" });
        var r = await RandevuAsync("Ayşe Kaya", "0532 1112233");
        var s = await Kapsam.Randevular.MusteriyeCevirAsync(r.Id);
        Assert.False(s.Yeni);
        Assert.Equal(kayitli.Id, s.Musteri.Id);
        Assert.Equal("Ayşe Kaya (eski)", s.Musteri.AdSoyad);
        Assert.Single(await Kapsam.Musteriler.ListeleAsync());
    }

    [Fact]
    public async Task TekrarCagrilirsa_IkinciMusteriAcilmaz()
    {
        var r = await RandevuAsync("Ali", "0532 111 22 33");
        var ilk = await Kapsam.Randevular.MusteriyeCevirAsync(r.Id);
        var ikinci = await Kapsam.Randevular.MusteriyeCevirAsync(r.Id);
        Assert.False(ikinci.Yeni);
        Assert.Equal(ilk.Musteri.Id, ikinci.Musteri.Id);
        Assert.Single(await Kapsam.Musteriler.ListeleAsync());
    }

    [Fact]
    public async Task AyniAnda_IkiCagri_TekMusteriAcar()
    {
        var r = await RandevuAsync("Ali", "0532 111 22 33");
        using var a = Vt.Fabrika.Olustur();
        using var b = Vt.Fabrika.Olustur();
        var sonuc = await Task.WhenAll(Task.Run(() => a.Randevular.MusteriyeCevirAsync(r.Id)), Task.Run(() => b.Randevular.MusteriyeCevirAsync(r.Id)));
        Assert.Single(sonuc, s => s.Yeni);
        Assert.Equal(sonuc[0].Musteri.Id, sonuc[1].Musteri.Id);
    }

    [Fact]
    public async Task BaskaEmlakcininMusterisi_VeRandevusu_Kullanilmaz()
    {
        var ben = Vt.Fabrika.AktifEmlakciId;
        var r = await RandevuAsync("Ali", "0532 111 22 33");
        Vt.Fabrika.AktifEmlakciId = (await Vt.EmlakciAcAsync("emlakci2", "İkinci")).Id;
        using (var diger = Vt.Fabrika.Olustur())
        {
            await diger.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "Ali", Telefon = "0532 111 22 33" });
            await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => diger.Randevular.MusteriyeCevirAsync(r.Id));
        }
        Vt.Fabrika.AktifEmlakciId = ben;

        var s = await Kapsam.Randevular.MusteriyeCevirAsync(r.Id);
        Assert.True(s.Yeni);
        Assert.Equal(ben, s.Musteri.EmlakciId);
    }
}
