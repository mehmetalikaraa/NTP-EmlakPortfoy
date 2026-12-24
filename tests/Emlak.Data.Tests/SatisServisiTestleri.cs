using Emlak.Data.Hatalar;
using Emlak.Data.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Tests;

public class SatisServisiTestleri : VeritabaniTestiTabani
{
    public SatisServisiTestleri(VeritabaniFixture vt) : base(vt) { }

    private static readonly DateOnly Bugun = Zaman.YerelTarih(DateTime.UtcNow);

    private static SatisKapatDto Dto(int ilanId, DateOnly? tarih = null, decimal fiyat = 1_900_000, decimal komisyon = 38_000, int? musteri = null) => new()
    { IlanId = ilanId, MusteriId = musteri, AliciAd = " Ayşe Alıcı ", AliciTelefon = " ", SonFiyat = fiyat, Komisyon = komisyon, Tarih = tarih ?? Bugun };

    private sealed class SabitZaman(DateTimeOffset an) : TimeProvider { public override DateTimeOffset GetUtcNow() => an; }

    [Theory]
    [InlineData(IlanTuru.Satilik, IlanDurumu.Satildi)]
    [InlineData(IlanTuru.Kiralik, IlanDurumu.Kiralandi)]
    public async Task Kapat_KaydiEkler_DurumuDegistirir(IlanTuru tur, IlanDurumu beklenen)
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Kapanan", tur: tur));
        var m = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "Ayşe Alıcı" });
        var s = await Kapsam.Satislar.KapatAsync(Dto(ilan.Id, musteri: m.Id));

        Assert.Equal(("Kapanan", tur, "Ayşe Alıcı", null, 2_000_000m, 1_900_000m, m.Id), (s.IlanBaslik, s.Tur, s.AliciAd, s.AliciTelefon, s.ListeFiyati, s.SonFiyat, s.MusteriId));
        using var k = Vt.Fabrika.Olustur();
        Assert.Equal(beklenen, (await k.Ilanlar.GetirAsync(ilan.Id)).Durum);
        Assert.Single(await k.Satislar.ListeleAsync());
    }

    [Fact]
    public async Task Kapat_AcikRandevulariIptalEder()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var r = await Kapsam.Randevular.ElleEkleAsync(new RandevuEkleDto { IlanId = ilan.Id, TalepEdenAd = "Ali", TalepEdenTelefon = "0532 111 22 33", Baslangic = DateTime.UtcNow.AddDays(2) });
        await Kapsam.Satislar.KapatAsync(Dto(ilan.Id));
        using var k = Vt.Fabrika.Olustur();
        Assert.Equal(RandevuDurumu.Iptal, (await k.Randevular.ListeleAsync()).Single(x => x.Id == r.Id).Durum);
    }

    [Fact]
    public async Task Kapat_KayitliSatisVarsaReddeder_KayitsizSatilmisIlanaIzinVerir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        await Kapsam.Ilanlar.DurumDegistirAsync(ilan.Id, IlanDurumu.Satildi);
        await Kapsam.Satislar.KapatAsync(Dto(ilan.Id));
        await Assert.ThrowsAsync<CakismaHatasi>(() => Kapsam.Satislar.KapatAsync(Dto(ilan.Id)));
        Assert.Single(await Kapsam.Satislar.ListeleAsync());
    }

    [Fact]
    public async Task Kapat_AyniAnda_YalnizcaBiriBasarir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var sonuclar = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            using var k = Vt.Fabrika.Olustur();
            try { await k.Satislar.KapatAsync(Dto(ilan.Id)); return true; }
            catch (CakismaHatasi) { return false; }
        }));
        Assert.Equal(1, sonuclar.Count(x => x));
        Assert.Single(await Kapsam.Satislar.ListeleAsync());
    }

    [Fact]
    public async Task Kapat_GecersizGirdiler_HicbirSeyDegistirmez()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        foreach (var d in new[] { Dto(ilan.Id, Bugun.AddDays(1)), Dto(ilan.Id, default(DateOnly)), Dto(ilan.Id, fiyat: 0), Dto(ilan.Id, komisyon: -1),
                                  Dto(ilan.Id, musteri: 999), Dto(ilan.Id) with { AliciAd = " " } })
            await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Satislar.KapatAsync(d));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Satislar.KapatAsync(Dto(999)));
        Assert.Empty(await Kapsam.Satislar.ListeleAsync());
        using var k = Vt.Fabrika.Olustur();
        Assert.Equal(IlanDurumu.Aktif, (await k.Ilanlar.GetirAsync(ilan.Id)).Durum);
    }

    [Fact]
    public async Task BaskaEmlakci_Kapatamaz_GormezVeGeriAlamaz()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var acik = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var musteri = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "Birincinin müşterisi" });
        var s = await Kapsam.Satislar.KapatAsync(Dto(ilan.Id));

        var ben = Vt.Fabrika.AktifEmlakciId;
        Vt.Fabrika.AktifEmlakciId = (await Vt.EmlakciAcAsync("emlakci2", "İkinci")).Id;
        using var ikinci = Vt.Fabrika.Olustur();
        Vt.Fabrika.AktifEmlakciId = ben;

        await Assert.ThrowsAsync<YetkiHatasi>(() => ikinci.Satislar.KapatAsync(Dto(acik.Id)));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => ikinci.Satislar.KapatAsync(Dto(acik.Id, musteri: musteri.Id)));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => ikinci.Satislar.GeriAlAsync(s.Id));
        Assert.Empty(await ikinci.Satislar.ListeleAsync());
        Assert.Equal(0, (await ikinci.Satislar.KazancAsync()).ToplamKomisyon);
        Assert.Single(await Kapsam.Satislar.ListeleAsync());
    }

    [Fact]
    public async Task GeriAl_KaydiSiler_IlaniAktifYapar()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var s = await Kapsam.Satislar.KapatAsync(Dto(ilan.Id));
        await Kapsam.Satislar.GeriAlAsync(s.Id);
        Assert.Empty(await Kapsam.Satislar.ListeleAsync());
        using var k = Vt.Fabrika.Olustur();
        Assert.Equal(IlanDurumu.Aktif, (await k.Ilanlar.GetirAsync(ilan.Id)).Durum);
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => k.Satislar.GeriAlAsync(s.Id));
    }

    [Fact]
    public async Task GeriAl_EskiKiralama_YeniKiralamayiBozmaz()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan(tur: IlanTuru.Kiralik));
        var eski = await Kapsam.Satislar.KapatAsync(Dto(ilan.Id, Bugun.AddYears(-1)));
        await Kapsam.Ilanlar.DurumDegistirAsync(ilan.Id, IlanDurumu.Aktif);
        await Kapsam.Satislar.KapatAsync(Dto(ilan.Id));
        await Kapsam.Satislar.GeriAlAsync(eski.Id);
        using var k = Vt.Fabrika.Olustur();
        Assert.Equal(IlanDurumu.Kiralandi, (await k.Ilanlar.GetirAsync(ilan.Id)).Durum);
        Assert.Single(await k.Satislar.ListeleAsync());
    }

    [Fact]
    public async Task IlanVeMusteriSilinse_KazancKalir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Silinecek"));
        var m = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "M" });
        var s = await Kapsam.Satislar.KapatAsync(Dto(ilan.Id, musteri: m.Id));
        using (var k = Vt.Fabrika.Olustur()) { await k.Ilanlar.SilAsync(ilan.Id); await k.Musteriler.SilAsync(m.Id); }

        using var son = Vt.Fabrika.Olustur();
        var kalan = Assert.Single(await son.Satislar.ListeleAsync());
        Assert.Equal((null, null, "Silinecek"), (kalan.IlanId, kalan.MusteriId, kalan.IlanBaslik));
        Assert.Equal(38_000, (await son.Satislar.KazancAsync()).BuAyKomisyon);
        await son.Satislar.GeriAlAsync(s.Id);
        Assert.Empty(await son.Satislar.ListeleAsync());
    }

    [Fact]
    public async Task Kazanc_AySinirlariYereldir_BosAylarSifirdir()
    {
        // UTC 30 Kasım 21:30 = Türkiye 1 Aralık 00:30
        var servis = new SatisServisi(Kapsam.Db, Kapsam.Ilanlar, new SabitZaman(new DateTimeOffset(2025, 11, 30, 21, 30, 0, TimeSpan.Zero)));
        async Task Ekle(DateOnly t, decimal k, IlanTuru tur = IlanTuru.Satilik) =>
            await servis.KapatAsync(Dto((await Kapsam.Ilanlar.OlusturAsync(YeniIlan(tur: tur))).Id, t, komisyon: k));
        await Ekle(new(2025, 12, 1), 10);
        await Ekle(new(2025, 11, 30), 20, IlanTuru.Kiralik);
        await Ekle(new(2025, 9, 1), 40);
        await Ekle(new(2025, 8, 31), 80); // dört aylık pencerenin dışında

        var o = await servis.KazancAsync(4);
        Assert.Equal(new[] { new AylikKazancDto(new(2025, 9, 1), 1, 0, 40), new(new(2025, 10, 1), 0, 0, 0), new(new(2025, 11, 1), 0, 1, 20), new(new(2025, 12, 1), 1, 0, 10) }, o.Aylar);
        Assert.Equal((10m, 70m, 2, 1), (o.BuAyKomisyon, o.ToplamKomisyon, o.SatisSayisi, o.KiralamaSayisi));
        Assert.Equal(2, (await servis.ListeleAsync(new(2025, 11, 1), new(2025, 12, 1))).Count);
    }
}
