using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Core.Tests;

public class ModelTestleri
{
    private static Ilan Ornek() => new()
    {
        Id = 7, Baslik = "Deniz manzaralı 3+1", Tur = IlanTuru.Satilik, Tip = IlanTipi.Daire, Fiyat = 6_500_000m, Il = "İstanbul", Ilce = "Kadıköy",
        OdaSayisi = "3+1", M2 = 145, Durum = IlanDurumu.Satildi, EvSahibiId = 2, GoruntulenmeSayisi = 12,
        OlusturmaTarihi = new DateTime(2025, 1, 10, 22, 0, 0, DateTimeKind.Utc),
        Fotograflar = { new IlanFotografi { Id = 1 }, new IlanFotografi { Id = 2 } }
    };

    [Fact]
    public void IlanSatiri_AlanlariBicimler()
    {
        var s = new IlanSatiri(Ornek(), "Ayşe Kaya");
        Assert.Equal(7, s.Id);
        Assert.Equal("Satılık", s.Tur);
        Assert.Equal("Satıldı", s.Durum);
        Assert.Equal(IlanDurumu.Satildi, s.DurumDeger);
        Assert.Equal(2, s.FotoSayisi);
        Assert.Equal("Ayşe Kaya", s.EvSahibiAdi);
        Assert.Equal(new DateTime(2025, 1, 11, 1, 0, 0), s.Olusturma); // UTC+3
    }

    [Fact]
    public void IlanSatiri_Listele_SahipAdiniEslestirir()
    {
        var liste = IlanSatiri.Listele(new[] { Ornek() }, new Dictionary<int, string> { [2] = "Ayşe" });
        Assert.Equal("Ayşe", Assert.Single(liste).EvSahibiAdi);
        Assert.Equal("", Assert.Single(IlanSatiri.Listele(new[] { Ornek() })).EvSahibiAdi);
    }

    [Fact]
    public void MusteriSatiri_KriterleriOzetler()
    {
        var s = new MusteriSatiri(new Musteri { Id = 1, AdSoyad = "Ali", ArananTur = IlanTuru.Kiralik, MaxFiyat = 30_000, ArananIl = "İstanbul", MinOda = 2, MaxOda = 3 });
        Assert.Equal("Kiralık", s.ArananTur);
        Assert.Equal("en çok 30.000 ₺", s.Butce);
        Assert.Equal("İstanbul", s.Konum);
        Assert.Equal("2-3 oda", s.Oda);
        Assert.Equal("-", s.Alan);
    }

    [Fact]
    public void RandevuSatiri_DurumVeSaat()
    {
        var utc = new DateTime(DateTime.UtcNow.Year + 1, 2, 1, 6, 0, 0, DateTimeKind.Utc);
        var s = new RandevuSatiri(new RandevuDto(3, 7, null, null, "Veli", "0555", utc, utc.AddMinutes(30), RandevuDurumu.Bekliyor, null, utc));
        Assert.True(s.Bekliyor);
        Assert.True(s.IptalEdilebilir);
        Assert.Equal("İlan #7", s.IlanBaslik);
        Assert.Equal(9, s.Baslangic.Hour);
    }

    [Fact]
    public void RandevuSatiri_TarihiGecenTalep_SuresiGectiGorunur_BekleyenSayilmaz()
    {
        var utc = DateTime.UtcNow.AddDays(-1);
        RandevuSatiri S(RandevuDurumu d) => new(new RandevuDto(3, 7, null, null, "Veli", "0555", utc, utc.AddMinutes(30), d, null, utc));
        Assert.False(S(RandevuDurumu.Bekliyor).Bekliyor);
        Assert.Equal("Süresi geçti", S(RandevuDurumu.Bekliyor).Durum);
        Assert.False(S(RandevuDurumu.Onaylandi).SuresiGecti);
    }

    [Fact]
    public void DuzenlemeModelleri_SurumuVeArananTipiTasir()
    {
        var ilan = Ornek();
        ilan.GuncellemeTarihi = new DateTime(2025, 2, 1, 6, 0, 0, DateTimeKind.Utc);
        Assert.Equal(ilan.GuncellemeTarihi, IlanDuzenlemeModeli.Ilandan(ilan).DtoOlustur().BilinenGuncelleme);

        var m = new Musteri { AdSoyad = "A", ArananTur = IlanTuru.Kiralik, ArananTip = IlanTipi.Isyeri };
        Assert.Equal(IlanTipi.Isyeri, MusteriDuzenlemeModeli.Musteriden(m).DtoOlustur().ArananTip);
        Assert.Equal("Kiralık işyeri", new MusteriSatiri(m).ArananTur);
    }

    [Fact]
    public void EslesenIlanSatiri_UyumuTasir()
    {
        var s = new EslesenIlanSatiri(new EslesenIlan(Ornek(), 82));
        Assert.Equal(7, s.Id);
        Assert.Equal(82, s.Uyum);
        Assert.Equal("İstanbul / Kadıköy", s.Konum);
    }

    [Fact]
    public void PanelOzeti_Dtoyudonusturur()
    {
        var utc = new DateTime(2025, 2, 1, 6, 0, 0, DateTimeKind.Utc);
        var dto = new PanelDto(
            new List<RandevuDto> { new(1, 1, "A", null, "x", "y", utc, utc.AddHours(1), RandevuDurumu.Onaylandi, null, utc) },
            4, 10, 5, new(), new() { new IlanIlgiDto(1, "A", 20, 3) },
            new() { new GunlukGoruntulenmeDto(new DateOnly(2025, 2, 1), 5), new GunlukGoruntulenmeDto(new DateOnly(2025, 2, 2), 7) });
        var o = new PanelOzeti(dto);
        Assert.Equal(4, o.BekleyenRandevu);
        Assert.Equal(1, o.BugunRandevuSayisi);
        Assert.Equal("01.02", o.Grafik[0].Etiket);
        Assert.Equal(12, o.ToplamGoruntulenme14Gun);
    }
}

public class DuzenlemeModeliTestleri
{
    [Fact]
    public void IlanModeli_BosAlanlariRaporlar()
    {
        var h = new IlanDuzenlemeModeli().Dogrula();
        Assert.Contains("Başlık gerekli.", h);
        Assert.Contains("Fiyat 0'dan büyük olmalı.", h);
        Assert.Contains("İl gerekli.", h);
        Assert.Contains("İlçe gerekli.", h);
    }

    [Fact]
    public void IlanModeli_GecerliIseDtoUretir()
    {
        var m = new IlanDuzenlemeModeli { Baslik = " Daire ", Fiyat = 100, Il = " Ankara", Ilce = "Çankaya", OdaSayisi = " 3 + 1 ", Mahalle = " ", M2 = 90 };
        Assert.Empty(m.Dogrula());
        var d = m.DtoOlustur();
        Assert.Equal("Daire", d.Baslik);
        Assert.Equal("Ankara", d.Il);
        Assert.Equal("3+1", d.OdaSayisi);
        Assert.Null(d.Mahalle);
        Assert.True(m.YeniKayit);
    }

    [Fact]
    public void IlanModeli_GecersizOdaVeAraliklar()
    {
        var m = new IlanDuzenlemeModeli { Baslik = "a", Fiyat = 1, Il = "a", Ilce = "b", OdaSayisi = "abc", M2 = 0, BinaYasi = 900, Kat = -9 };
        Assert.Equal(4, m.Dogrula().Count);
    }

    [Fact]
    public void IlanModeli_DtoDogrulayiciylaUyumlu()
    {
        var m = new IlanDuzenlemeModeli { Baslik = "x", Fiyat = 5, Il = "a", Ilce = "b" };
        Emlak.Data.Hatalar.Dogrulayici.Dogrula(m.DtoOlustur()); // fırlatmamalı
    }

    [Fact]
    public void IlanModeli_GeciciIlanOdaToplamiHesaplar()
    {
        var m = new IlanDuzenlemeModeli { Id = 3, Baslik = "x", OdaSayisi = "3+1" };
        Assert.Equal(4, m.GeciciIlan().Oda);
        Assert.False(m.YeniKayit);
    }

    [Fact]
    public void MusteriModeli_AralikVeEpostaKontrol()
    {
        var m = new MusteriDuzenlemeModeli { AdSoyad = "A", Email = "yanlis", MinFiyat = 10, MaxFiyat = 5, MinOda = 4, MaxOda = 2, MinM2 = 100, MaxM2 = 50 };
        Assert.Equal(4, m.Dogrula().Count);
        m = new MusteriDuzenlemeModeli { AdSoyad = "A", Email = "a@b.com", MinFiyat = 5, MaxFiyat = 10 };
        Assert.Empty(m.Dogrula());
        Assert.Equal("A", m.DtoOlustur().AdSoyad);
    }

    [Fact]
    public void MusteriModeli_MusteridenGeriDonusumluDur()
    {
        var m = MusteriDuzenlemeModeli.Musteriden(new Musteri { Id = 9, AdSoyad = "Z", ArananTur = IlanTuru.Satilik, MinM2 = 50 });
        var d = m.DtoOlustur();
        Assert.Equal(9, d.Id);
        Assert.Equal(IlanTuru.Satilik, d.ArananTur);
        Assert.Equal(50, d.MinM2);
    }

    [Fact]
    public void EvSahibiModeli_AdGerekli()
    {
        Assert.Single(new EvSahibiDuzenlemeModeli().Dogrula());
        Assert.Empty(new EvSahibiDuzenlemeModeli { AdSoyad = "A", Telefon = " 0532 " }.Dogrula());
        Assert.Equal("0532", new EvSahibiDuzenlemeModeli { AdSoyad = "A", Telefon = " 0532 " }.DtoOlustur().Telefon);
    }

    [Fact]
    public void RandevuModeli_YerelSaatiUtcyeCevirir()
    {
        var m = new RandevuEklemeModeli { IlanId = 1, TalepEdenAd = "A", TalepEdenTelefon = "1", Tarih = new DateOnly(2025, 6, 1), Saat = new TimeOnly(10, 0), SureDakika = 45 };
        Assert.Empty(m.Dogrula());
        var d = m.DtoOlustur();
        Assert.Equal(new DateTime(2025, 6, 1, 7, 0, 0, DateTimeKind.Utc), d.Baslangic);
        Assert.Equal(d.Baslangic.AddMinutes(45), d.Bitis);
    }

    [Fact]
    public void RandevuModeli_EksikAlanlar()
    {
        var h = new RandevuEklemeModeli { SureDakika = 1 }.Dogrula();
        Assert.Equal(4, h.Count);
    }
}

public class RandevuCakismaTestleri
{
    private static RandevuSatiri R(int id, int saat, int dakika, int sureDk, RandevuDurumu durum = RandevuDurumu.Onaylandi)
    {
        var bas = new DateTime(2025, 5, 5, saat - 3, dakika, 0, DateTimeKind.Utc); // yerel saat = UTC+3
        return new RandevuSatiri(new RandevuDto(id, 1, "İlan", null, "Ad", "0", bas, bas.AddMinutes(sureDk), durum, null, bas));
    }

    [Fact]
    public void ArdisikRandevularCakismaz()
    {
        var sonuc = Emlak.WinForms.Core.Servisler.RandevuCakismaBulucu.Bul(new[] { R(1, 10, 0, 30), R(2, 10, 30, 30) });
        Assert.Empty(sonuc);
    }

    [Fact]
    public void KesisenRandevularIsaretlenir()
    {
        var sonuc = Emlak.WinForms.Core.Servisler.RandevuCakismaBulucu.Bul(new[] { R(1, 10, 0, 60), R(2, 10, 30, 30), R(3, 12, 0, 30) });
        Assert.Equal(new[] { 1, 2 }, sonuc.OrderBy(x => x));
    }

    [Fact]
    public void IptalVeReddedilenSayilmaz()
    {
        var sonuc = Emlak.WinForms.Core.Servisler.RandevuCakismaBulucu.Bul(new[]
        {
            R(1, 10, 0, 60), R(2, 10, 30, 30, RandevuDurumu.Iptal), R(3, 10, 15, 30, RandevuDurumu.Reddedildi)
        });
        Assert.Empty(sonuc);
    }

    [Fact]
    public void UzunRandevuAraya_GirenHerkesiIsaretler()
    {
        var liste = new[] { R(1, 9, 0, 180), R(2, 10, 0, 30, RandevuDurumu.Bekliyor), R(3, 11, 0, 30, RandevuDurumu.Bekliyor) };
        var n = Emlak.WinForms.Core.Servisler.RandevuCakismaBulucu.Isaretle(liste);
        Assert.Equal(3, n);
        Assert.All(liste, r => Assert.Equal("Çakışma", r.Uyari));
    }
}
