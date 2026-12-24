using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Tests;

public class EslesmeTestleri : VeritabaniTestiTabani
{
    public EslesmeTestleri(VeritabaniFixture vt) : base(vt) { }

    [Fact]
    public async Task EslesenIlanlar_UyumaGoreAzalanSirada_AktifOlmayanlarHaric()
    {
        var tam = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Tam uyum", 6_000_000, oda: "3+1", m2: 130));
        var kismi = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Bütçe %5 aşıyor", 6_300_000, oda: "3+1", m2: 130));   // fiyat kısmi puan
        var konumFarkli = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Başka ilçe", 6_000_000, ilce: "Üsküdar", oda: "3+1", m2: 130));
        var pasif = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Pasif", 6_000_000, oda: "3+1", m2: 130) with { Durum = IlanDurumu.Pasif });
        var kiralik = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Kiralık", 6_000_000, oda: "3+1", m2: 130, tur: IlanTuru.Kiralik));
        var cokPahali = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Çok pahalı", 12_000_000, il: "Ankara", ilce: "Çankaya", oda: "6+2", m2: 400));

        var m = await Kapsam.Musteriler.OlusturAsync(new MusteriDto
        {
            AdSoyad = "Aranan Müşteri", ArananTur = IlanTuru.Satilik, MinFiyat = 5_000_000, MaxFiyat = 6_000_000,
            ArananIl = "istanbul", ArananIlce = "KADIKÖY", MinOda = 3, MaxOda = 4, MinM2 = 100
        });

        var sonuc = await Kapsam.Portfoy.EslesenIlanlarAsync(m.Id);
        var idler = sonuc.Select(x => x.Ilan.Id).ToList();

        Assert.Equal(tam.Id, idler[0]);
        Assert.Equal(100, sonuc[0].Uyum);
        Assert.Equal(new[] { tam.Id, kismi.Id, konumFarkli.Id }, idler);
        Assert.True(sonuc[1].Uyum is > 80 and < 100);
        Assert.True(sonuc.Zip(sonuc.Skip(1), (a, b) => a.Uyum >= b.Uyum).All(x => x));
        Assert.DoesNotContain(pasif.Id, idler);
        Assert.DoesNotContain(kiralik.Id, idler);
        Assert.DoesNotContain(cokPahali.Id, idler);

        // Eşik yükseltilince listeden düşer.
        var yuksek = await Kapsam.Portfoy.EslesenIlanlarAsync(m.Id, 99);
        Assert.Single(yuksek);
    }

    [Fact]
    public async Task EslesenIlanlar_BaskaTipVeButceyiCokAsan_Onerilmez()
    {
        var daire = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Daire", 6_000_000));
        var sinirda = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("%25 üstü", 7_500_000));
        await Kapsam.Ilanlar.OlusturAsync(YeniIlan("%25'ten fazla", 7_500_001));
        await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Arsa", 6_000_000, oda: null) with { Tip = IlanTipi.Arsa });
        var m = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "A", ArananTip = IlanTipi.Daire, MaxFiyat = 6_000_000 });

        Assert.Equal(new[] { daire.Id, sinirda.Id }, (await Kapsam.Portfoy.EslesenIlanlarAsync(m.Id)).Select(x => x.Ilan.Id));
    }

    [Fact]
    public async Task EslesenMusteriler_TersYonde_Siralanir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Daire", 6_000_000, oda: "3+1", m2: 130));
        var iyi = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "B İyi", ArananTur = IlanTuru.Satilik, MaxFiyat = 7_000_000, ArananIl = "İstanbul", MinOda = 3 });
        var orta = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "A Orta", ArananTur = IlanTuru.Satilik, MaxFiyat = 6_000_000, ArananIl = "İstanbul", ArananIlce = "Beşiktaş", MinOda = 3 });
        await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "Kiracı", ArananTur = IlanTuru.Kiralik });

        var sonuc = await Kapsam.Portfoy.EslesenMusterilerAsync(ilan.Id);
        Assert.Equal(new[] { iyi.Id, orta.Id }, sonuc.Select(x => x.Musteri.Id).ToArray());
        Assert.Equal(100, sonuc[0].Uyum);
        Assert.True(sonuc[0].Uyum > sonuc[1].Uyum);
    }

    [Fact]
    public async Task Eslesme_BilinmeyenKayitlar_Hatalar()
    {
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Portfoy.EslesenIlanlarAsync(404));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Portfoy.EslesenMusterilerAsync(404));
    }

    [Fact]
    public async Task PdfOlustur_PdfUretir_GecmiseKaydeder_Dogrular()
    {
        var m = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "PDF Müşteri" });
        var i1 = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Bir"));
        var i2 = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("İki"));

        var sonuc = await Kapsam.Portfoy.PdfOlusturAsync(new PortfoyOlusturDto { MusteriId = m.Id, IlanIdleri = { i1.Id, i2.Id, i1.Id } }, "Danışman", "http://localhost:5080");
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(sonuc.Pdf, 0, 4));
        var gecmis = await Kapsam.Portfoy.GecmisAsync();
        Assert.Single(gecmis);
        Assert.Equal(2, gecmis[0].Ilanlar.Count);

        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Portfoy.PdfOlusturAsync(new PortfoyOlusturDto { MusteriId = m.Id }, "D", "http://x"));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Portfoy.PdfOlusturAsync(new PortfoyOlusturDto { MusteriId = m.Id, IlanIdleri = { 9999 } }, "D", "http://x"));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Portfoy.PdfOlusturAsync(new PortfoyOlusturDto { MusteriId = 999, IlanIdleri = { i1.Id } }, "D", "http://x"));
    }
}

public class MusteriVeEvSahibiTestleri : VeritabaniTestiTabani
{
    public MusteriVeEvSahibiTestleri(VeritabaniFixture vt) : base(vt) { }

    [Fact]
    public async Task Musteri_Crud_VeArama()
    {
        var m = await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "  Zeynep Kara ", ArananTur = IlanTuru.Kiralik });
        Assert.Equal("Zeynep Kara", m.AdSoyad);
        await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "Can Demir" });

        Assert.Equal(2, (await Kapsam.Musteriler.ListeleAsync()).Count);
        Assert.Single(await Kapsam.Musteriler.ListeleAsync("zeyn"));

        var g = await Kapsam.Musteriler.GuncelleAsync(m.Id, new MusteriDto { AdSoyad = "Zeynep Yıldız", MaxFiyat = 30_000 });
        Assert.Equal("Zeynep Yıldız", g.AdSoyad);
        Assert.Equal(30_000m, g.MaxFiyat);

        await Kapsam.Musteriler.SilAsync(m.Id);
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.Musteriler.GetirAsync(m.Id));
    }

    [Fact]
    public async Task Musteri_Dogrulama()
    {
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "" }));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "A", Email = "gecersiz" }));
        var h = await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "A", MinFiyat = 10, MaxFiyat = 5 }));
        Assert.Contains("fiyat", h.Message);
    }

    [Fact]
    public async Task EvSahibi_Crud_VeIlanSilinceNull()
    {
        var s = await Kapsam.EvSahipleri.OlusturAsync(new EvSahibiDto { AdSoyad = " Mehmet " });
        Assert.Equal("Mehmet", s.AdSoyad);
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan() with { EvSahibiId = s.Id });
        Assert.Equal(s.Id, ilan.EvSahibiId);

        await Kapsam.EvSahipleri.GuncelleAsync(s.Id, new EvSahibiDto { AdSoyad = "Mehmet Y", Telefon = "0532" });
        Assert.Equal("0532", (await Kapsam.EvSahipleri.GetirAsync(s.Id)).Telefon);

        await Kapsam.EvSahipleri.SilAsync(s.Id);
        Assert.Null((await Kapsam.Ilanlar.GetirAsync(ilan.Id)).EvSahibiId); // ON DELETE SET NULL
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Kapsam.EvSahipleri.GetirAsync(s.Id));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Kapsam.EvSahipleri.OlusturAsync(new EvSahibiDto { AdSoyad = "" }));
    }
}

public class PanelServisiTestleri : VeritabaniTestiTabani
{
    public PanelServisiTestleri(VeritabaniFixture vt) : base(vt) { }

    [Fact]
    public async Task BosVeritabani_SifirDegerler_ve14GunlukGrafik()
    {
        var p = await Kapsam.Panel.GetirAsync();
        Assert.Equal(0, p.AktifIlanSayisi);
        Assert.Equal(0, p.MusteriSayisi);
        Assert.Equal(0, p.BekleyenRandevuSayisi);
        Assert.Empty(p.BugunkuRandevular);
        Assert.Equal(14, p.SonOnDortGun.Count);
        Assert.Equal(Zaman.YerelTarih(DateTime.UtcNow), p.SonOnDortGun[^1].Tarih);
    }

    [Fact]
    public async Task Istatistikler_Dogru_Hesaplanir()
    {
        var a1 = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("A1"));
        var a2 = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("A2"));
        await Kapsam.Ilanlar.OlusturAsync(YeniIlan("Pasif") with { Durum = IlanDurumu.Pasif });
        await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "M1" });
        await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = "M2" });

        // Bugün yerel 12:00 onaylı randevu + yarın bekleyen talep.
        var bugun = Zaman.YerelTarih(DateTime.UtcNow);
        // Servis geçmiş saate randevu eklemez; test günün her saatinde çalışsın diye kayıt doğrudan yazılır.
        var oglen = Zaman.UtcYap(bugun, new TimeOnly(12, 0));
        Kapsam.Db.Randevular.Add(new Randevu
        { EmlakciId = a1.EmlakciId, IlanId = a1.Id, TalepEdenAd = "X", TalepEdenTelefon = "1", Baslangic = oglen, Bitis = oglen.AddMinutes(30), Durum = RandevuDurumu.Onaylandi });
        await Kapsam.Db.SaveChangesAsync();
        var gelecek = bugun.AddDays(3);
        while (gelecek.DayOfWeek == DayOfWeek.Sunday) gelecek = gelecek.AddDays(1);
        await Kapsam.Randevular.TalepOlusturAsync(a2.HerkeseAcikKod, "Y", "1234567", Zaman.UtcYap(gelecek, new TimeOnly(10, 0)));

        // Görüntülenme/favori: a1 -> 2 görüntülenme + 1 favori, a2 -> 1 görüntülenme.
        var db = Kapsam.Db;
        db.Goruntulenmeler.AddRange(
            new Goruntulenme { IlanId = a1.Id, ZiyaretciKodu = "z1", Tarih = DateTime.UtcNow },
            new Goruntulenme { IlanId = a1.Id, ZiyaretciKodu = "z2", Tarih = DateTime.UtcNow },
            new Goruntulenme { IlanId = a2.Id, ZiyaretciKodu = "z1", Tarih = DateTime.UtcNow.AddDays(-2) },
            new Goruntulenme { IlanId = a2.Id, ZiyaretciKodu = "z9", Tarih = DateTime.UtcNow.AddDays(-30) });
        db.Favoriler.Add(new Favori { IlanId = a1.Id, ZiyaretciKodu = "z1" });
        await db.Ilanlar.Where(i => i.Id == a1.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.GoruntulenmeSayisi, 2));
        await db.Ilanlar.Where(i => i.Id == a2.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.GoruntulenmeSayisi, 1));
        await db.SaveChangesAsync();

        var p = await Kapsam.Panel.GetirAsync();
        Assert.Equal(2, p.AktifIlanSayisi);
        Assert.Equal(2, p.MusteriSayisi);
        Assert.Equal(1, p.BekleyenRandevuSayisi);
        var bugunku = Assert.Single(p.BugunkuRandevular);
        Assert.Equal("A1", bugunku.IlanBaslik);

        Assert.Equal(2, p.IlanBasinaIlgi.Count);
        Assert.Equal("A1", p.IlanBasinaIlgi[0].Baslik);
        Assert.Equal(2, p.IlanBasinaIlgi[0].Goruntulenme);
        Assert.Equal(1, p.IlanBasinaIlgi[0].Favori);
        Assert.Equal("A1", p.EnCokIlgiGoren[0].Baslik);

        Assert.Equal(2, p.SonOnDortGun[^1].Sayi);   // bugün
        Assert.Equal(1, p.SonOnDortGun[^3].Sayi);   // 2 gün önce
        Assert.Equal(3, p.SonOnDortGun.Sum(g => g.Sayi)); // 30 gün önceki grafik dışı
    }
}
