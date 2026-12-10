using Emlak.Data.Hatalar;
using Emlak.Data.Repositories;
using Emlak.Shared;

namespace Emlak.Data.Tests;

public class IlanServisiTestleri : VeritabaniTestiTabani
{
    public IlanServisiTestleri(VeritabaniFixture vt) : base(vt) { }

    [Fact]
    public async Task Olustur_KodUretir_OdaToplamiHesaplar_Getirir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan(oda: "3+1"));
        Assert.True(ilan.Id > 0);
        Assert.Equal(8, ilan.HerkeseAcikKod.Length);
        Assert.Equal(4, ilan.Oda);
        Assert.Equal(IlanDurumu.Aktif, ilan.Durum);

        var getirilen = await Kapsam.Ilanlar.GetirAsync(ilan.Id);
        Assert.Equal("Test İlanı", getirilen.Baslik);
    }

    [Fact]
    public async Task Guncelle_AlanlariDegistirir_VeDurumuUygular()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var guncel = await Kapsam.Ilanlar.GuncelleAsync(ilan.Id, YeniIlan("Yeni Başlık", 3_500_000, oda: "2+1") with { Durum = IlanDurumu.Pasif });
        Assert.Equal("Yeni Başlık", guncel.Baslik);
        Assert.Equal(3_500_000m, guncel.Fiyat);
        Assert.Equal(3, guncel.Oda);
        Assert.Equal(IlanDurumu.Pasif, guncel.Durum);
    }

    [Fact]
    public async Task DurumDegistir_VeSil_Calisir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var satildi = await Kapsam.Ilanlar.DurumDegistirAsync(ilan.Id, IlanDurumu.Satildi);
        Assert.Equal(IlanDurumu.Satildi, satildi.Durum);

        var dosyalar = await Kapsam.Ilanlar.SilAsync(ilan.Id);
        Assert.Empty(dosyalar);
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Ilanlar.GetirAsync(ilan.Id));
    }

    [Fact]
    public async Task Liste_FiltreVeSayfalama()
    {
        for (int i = 1; i <= 5; i++) await Kapsam.Ilanlar.OlusturAsync(YeniIlan($"Daire {i}", i * 1_000_000));
        await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Kiralık Ev", 25_000, "Ankara", "Çankaya", tur: IlanTuru.Kiralik));

        var hepsi = await Kapsam.Ilanlar.ListeleAsync(new IlanFiltre(), 1, 4);
        Assert.Equal(6, hepsi.Toplam);
        Assert.Equal(4, hepsi.Ogeler.Count);

        var ikinci = await Kapsam.Ilanlar.ListeleAsync(new IlanFiltre(), 2, 4);
        Assert.Equal(2, ikinci.Ogeler.Count);

        var kiralik = await Kapsam.Ilanlar.ListeleAsync(new IlanFiltre { Tur = IlanTuru.Kiralik });
        Assert.Single(kiralik.Ogeler);
        var fiyat = await Kapsam.Ilanlar.ListeleAsync(new IlanFiltre { Tur = IlanTuru.Satilik, MinFiyat = 2_000_000, MaxFiyat = 4_000_000 });
        Assert.Equal(3, fiyat.Toplam);
        var metin = await Kapsam.Ilanlar.ListeleAsync(new IlanFiltre { Metin = "daire 3" });
        Assert.Single(metin.Ogeler);
        var il = await Kapsam.Ilanlar.ListeleAsync(new IlanFiltre { Il = "ankara" });
        Assert.Single(il.Ogeler);
    }

    [Fact]
    public async Task BilinmeyenKayit_KayitBulunamadiHatasi()
    {
        var h = await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Ilanlar.GetirAsync(9999));
        Assert.Equal("İlan bulunamadı.", h.Message);
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Ilanlar.GuncelleAsync(9999, YeniIlan()));
    }

    [Fact]
    public async Task Dogrulama_GecersizGirdiyiReddeder()
    {
        var h = await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Ilanlar.OlusturAsync(YeniIlan("", 100)));
        Assert.Contains("Başlık gerekli.", h.Message);
        Assert.True(h.Hatalar.ContainsKey("Baslik"));

        var fiyat = await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Ilanlar.OlusturAsync(YeniIlan(fiyat: 0)));
        Assert.Contains("Fiyat", fiyat.Message);

        var oda = await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Ilanlar.OlusturAsync(YeniIlan(oda: "abc")));
        Assert.Contains("Oda sayısı", oda.Message);

        var sahip = await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Ilanlar.OlusturAsync(YeniIlan() with { EvSahibiId = 777 }));
        Assert.Equal("Ev sahibi bulunamadı.", sahip.Message);
    }

    [Fact]
    public void Istisnalar_OrtakAtadanTurer()
    {
        Assert.IsAssignableFrom<EmlakHatasi>(new DogrulamaHatasi("x"));
        Assert.IsAssignableFrom<EmlakHatasi>(new KayitBulunamadiHatasi("İlan"));
        Assert.IsAssignableFrom<EmlakHatasi>(new CakismaHatasi("x"));
        Assert.IsAssignableFrom<EmlakHatasi>(new GecersizIslemHatasi("x"));
    }
}

public class RepositoryTestleri : VeritabaniTestiTabani
{
    public RepositoryTestleri(VeritabaniFixture vt) : base(vt) { }

    [Fact]
    public async Task GenericRepository_Crud_Calisir()
    {
        IRepository<Emlak.Data.Models.EvSahibi> repo = new Repository<Emlak.Data.Models.EvSahibi>(Kapsam.Db);
        var x = new Emlak.Data.Models.EvSahibi { AdSoyad = "Ali" };
        await repo.EkleAsync(x);
        Assert.True(x.Id > 0);
        Assert.Equal(1, await repo.SayAsync());
        Assert.True(await repo.VarMiAsync(e => e.AdSoyad == "Ali"));

        x.AdSoyad = "Veli";
        await repo.GuncelleAsync(x);
        Assert.Equal("Veli", (await repo.GetirAsync(x.Id))!.AdSoyad);

        for (int i = 0; i < 4; i++) await repo.EkleAsync(new Emlak.Data.Models.EvSahibi { AdSoyad = "K" + i });
        var sayfa = await repo.SayfaliListeleAsync(e => e.AdSoyad.StartsWith("K"), 2, 3);
        Assert.Equal(4, sayfa.Toplam);
        Assert.Single(sayfa.Ogeler);

        await repo.SilAsync(x);
        Assert.Null(await repo.GetirAsync(x.Id));
    }

    [Fact]
    public async Task IlanRepository_KodlaGetir_VeAra()
    {
        var repo = new IlanRepository(Kapsam.Db);
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Manzaralı Villa"));
        var bulunan = await repo.KodlaGetirAsync(ilan.HerkeseAcikKod);
        Assert.Equal(ilan.Id, bulunan!.Id);
        Assert.Null(await repo.KodlaGetirAsync("yok-boyle-kod"));

        var sonuc = await repo.AraAsync(new IlanFiltre { Metin = "villa", Durum = IlanDurumu.Aktif }, 1, 10);
        Assert.Single(sonuc.Ogeler);
        var yuzde = await repo.AraAsync(new IlanFiltre { Metin = "%" }, 1, 10);
        Assert.Empty(yuzde.Ogeler); // LIKE joker karakterleri kaçışlanır
    }
}
