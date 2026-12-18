using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Data.YapayZeka;
using Emlak.Shared;

namespace Emlak.Data.Tests.YapayZeka;

public class IlanAnaliziTestleri
{
    private static Ilan I(int id, decimal fiyat, int? m2 = 100, string ilce = "Kadıköy") => new()
    {
        Id = id, Baslik = "t" + id, Fiyat = fiyat, M2 = m2, Il = "İstanbul", Ilce = ilce, Oda = 3,
        Tur = IlanTuru.Satilik, Tip = IlanTipi.Daire, Durum = IlanDurumu.Aktif, OlusturmaTarihi = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    };

    private static readonly DateTime Simdi = new(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Ilcedeki_benzerlerin_m2_fiyatina_gore_sapma_hesaplanir()
    {
        var digerleri = new[] { I(2, 5_000_000), I(3, 5_000_000), I(4, 5_000_000), I(5, 9_000_000, ilce: "Üsküdar") };
        var a = IlanAnalizci.Analiz(I(1, 6_000_000), digerleri, 5, 0, 0, Simdi);
        Assert.Equal(3, a.Fiyat.BenzerSayisi);
        Assert.True(a.Fiyat.M2BazliMi);
        Assert.Equal(5_000_000m, a.Fiyat.BeklenenFiyat);
        Assert.Equal(20m, a.Fiyat.SapmaYuzde);
    }

    [Fact]
    public void Ilcede_yeterli_benzer_yoksa_ile_genisler()
    {
        var digerleri = new[] { I(2, 5_000_000, ilce: "Üsküdar"), I(3, 5_000_000, ilce: "Beşiktaş"), I(4, 5_000_000, ilce: "Şişli") };
        var f = IlanAnalizci.Karsilastir(I(1, 5_000_000), digerleri);
        Assert.Equal(3, f.BenzerSayisi);
        Assert.Contains("ili geneli", f.Kapsam);
    }

    [Fact]
    public void Yeterli_benzer_yoksa_karsilastirma_yapilmaz()
    {
        var f = IlanAnalizci.Karsilastir(I(1, 5_000_000), new[] { I(2, 4_000_000) });
        Assert.Null(f.BeklenenFiyat);
        Assert.Null(f.SapmaYuzde);
    }

    [Fact]
    public void Pasif_ve_farkli_tipteki_ilanlar_dikkate_alinmaz()
    {
        var pasif = I(2, 1_000_000); pasif.Durum = IlanDurumu.Pasif;
        var villa = I(3, 1_000_000); villa.Tip = IlanTipi.Villa;
        var kira = I(4, 1_000_000); kira.Tur = IlanTuru.Kiralik;
        Assert.Equal(0, IlanAnalizci.Karsilastir(I(1, 5_000_000), new[] { pasif, villa, kira }).BenzerSayisi);
    }

    [Fact]
    public void Cok_bakilan_ama_randevusuz_pahali_ilan_fiyat_uyarisi_verir()
    {
        var p = IlanAnalizci.Performans(100, 2, 0, 20, 25m);
        Assert.Equal(PerformansDurumu.CokBakilanRandevuYok, p.Durum);
        Assert.Contains("fiyatın yüksek", p.Yorum);
    }

    [Fact]
    public void Cok_bakilan_ama_randevusuz_normal_fiyatli_ilan_baska_neden_onerir()
    {
        var p = IlanAnalizci.Performans(100, 2, 0, 20, 0m);
        Assert.Equal(PerformansDurumu.CokBakilanRandevuYok, p.Durum);
        Assert.DoesNotContain("fiyatın yüksek", p.Yorum);
    }

    [Fact]
    public void Eski_ve_az_gorulen_ilan_az_ilgi_olarak_isaretlenir() =>
        Assert.Equal(PerformansDurumu.AzIlgi, IlanAnalizci.Performans(3, 0, 0, 30, null).Durum);

    [Fact]
    public void Yeni_ilan_icin_beklemek_onerilir() =>
        Assert.Equal(PerformansDurumu.YeniIlan, IlanAnalizci.Performans(2, 0, 0, 1, null).Durum);

    [Fact]
    public void Randevusu_olan_ilan_saglikli_sayilir() =>
        Assert.Equal(PerformansDurumu.Saglikli, IlanAnalizci.Performans(100, 3, 4, 20, 30m).Durum);
}

public class EslesmeNedenleriTestleri
{
    [Fact]
    public void Uyan_ve_eksik_noktalar_ayri_listelenir()
    {
        var m = new Musteri { AdSoyad = "A", MaxFiyat = 5_000_000, ArananIl = "İstanbul", ArananIlce = "Kadıköy", MinOda = 2, MaxOda = 2 };
        var i = new Ilan { Fiyat = 5_200_000, Il = "İstanbul", Ilce = "Kadıköy", Oda = 3, Tur = IlanTuru.Satilik };
        var n = EslesmeAciklayici.Acikla(m, i);
        Assert.Contains(n.Olumlu, x => x.Contains("istediği bölgede"));
        Assert.Contains(n.Eksik, x => x.Contains("fiyat bütçenin"));
        Assert.Contains(n.Eksik, x => x.Contains("oda sayısı 3"));
    }

    [Fact]
    public void Kriteri_olmayan_musteri_icin_bos_donmez()
    {
        var n = EslesmeAciklayici.Acikla(new Musteri { AdSoyad = "A" }, new Ilan { Fiyat = 1 });
        Assert.NotEmpty(n.Olumlu);
    }
}
