using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;

namespace Emlak.Api.Tests;

public class EslestirmeServisiTests
{
    private readonly EslestirmeServisi _s = new();

    private static Ilan Ilan(decimal fiyat = 5_000_000, string il = "İstanbul", string ilce = "Kadıköy", int? oda = 4, int? m2 = 120,
        IlanTuru tur = IlanTuru.Satilik, IlanDurumu durum = IlanDurumu.Aktif) =>
        new() { Fiyat = fiyat, Il = il, Ilce = ilce, Oda = oda, M2 = m2, Tur = tur, Durum = durum };

    private static Musteri Musteri() => new()
    {
        ArananTur = IlanTuru.Satilik, MinFiyat = 4_000_000, MaxFiyat = 6_000_000, ArananIl = "İstanbul", ArananIlce = "Kadıköy",
        MinOda = 3, MaxOda = 4, MinM2 = 100, MaxM2 = 150
    };

    [Fact] public void Tam_uyum_100_verir() => Assert.Equal(100, _s.Puanla(Musteri(), Ilan()));

    [Fact] public void Tur_uyusmazsa_sifir() => Assert.Equal(0, _s.Puanla(Musteri(), Ilan(tur: IlanTuru.Kiralik)));

    [Theory]
    [InlineData(IlanDurumu.Satildi)] [InlineData(IlanDurumu.Kiralandi)] [InlineData(IlanDurumu.Pasif)]
    public void Aktif_olmayan_ilan_sifir(IlanDurumu d) => Assert.Equal(0, _s.Puanla(Musteri(), Ilan(durum: d)));

    [Fact]
    public void Butce_yuzde_5_asimi_kismi_puan()
    {
        // max 6.000.000, ilan 6.300.000 => %5 aşım => fiyat bileşeni 0.75 * 35 = 26.25 => toplam 91.25 -> 91
        Assert.Equal(91, _s.Puanla(Musteri(), Ilan(fiyat: 6_300_000)));
    }

    [Fact]
    public void Butce_yuzde_10_asimi_yarim_puan() =>
        Assert.Equal(83, _s.Puanla(Musteri(), Ilan(fiyat: 6_600_000))); // 100 - 17.5 = 82.5 -> 83 (yukarı yuvarlama)

    [Fact]
    public void Butce_yuzde_10dan_fazla_asimda_fiyat_puani_sifir() => Assert.Equal(65, _s.Puanla(Musteri(), Ilan(fiyat: 6_700_000)));

    [Fact]
    public void Butce_alt_sinirin_altinda_da_toleransli() => Assert.Equal(91, _s.Puanla(Musteri(), Ilan(fiyat: 3_800_000)));

    [Fact] public void Il_ayni_ilce_farkli_yarim_konum_puani() => Assert.Equal(88, _s.Puanla(Musteri(), Ilan(ilce: "Üsküdar"))); // 100 - 12.5

    [Fact] public void Il_farkli_konum_puani_sifir() => Assert.Equal(75, _s.Puanla(Musteri(), Ilan(il: "Ankara", ilce: "Çankaya")));

    [Fact] public void Turkce_buyuk_kucuk_harf_ve_karakter_farki_yok_sayilir() =>
        Assert.Equal(100, _s.Puanla(Musteri(), Ilan(il: "ISTANBUL", ilce: "KADIKÖY")));

    [Fact] public void Oda_bir_fark_yarim_puan() => Assert.Equal(90, _s.Puanla(Musteri(), Ilan(oda: 5)));
    [Fact] public void Oda_iki_fark_sifir() => Assert.Equal(80, _s.Puanla(Musteri(), Ilan(oda: 6)));
    [Fact] public void Oda_bilinmiyorsa_ve_kriter_varsa_sifir() => Assert.Equal(80, _s.Puanla(Musteri(), Ilan(oda: null)));
    [Fact] public void M2_tolerans_icinde_kismi() => Assert.Equal(95, _s.Puanla(Musteri(), Ilan(m2: 95)));  // %5 sapma => 0.75*20 = 15 => 95
    [Fact] public void M2_asiri_sapmada_sifir() => Assert.Equal(80, _s.Puanla(Musteri(), Ilan(m2: 60)));

    [Fact]
    public void Kriter_girilmemisse_tum_bilesenler_tam()
    {
        var bos = new Musteri();
        Assert.Equal(100, _s.Puanla(bos, Ilan(tur: IlanTuru.Kiralik, oda: null, m2: null)));
    }

    [Fact]
    public void Sadece_tur_ve_fiyat_girilmis()
    {
        var m = new Musteri { ArananTur = IlanTuru.Kiralik, MaxFiyat = 30_000 };
        Assert.Equal(100, _s.Puanla(m, Ilan(fiyat: 25_000, tur: IlanTuru.Kiralik)));
        Assert.Equal(65, _s.Puanla(m, Ilan(fiyat: 37_500, tur: IlanTuru.Kiralik))); // tam %25 üstü: fiyat puanı yok
        Assert.Equal(0, _s.Puanla(m, Ilan(fiyat: 40_000, tur: IlanTuru.Kiralik)));  // %25'ten fazla aşıyor: önerilmez
    }

    [Fact]
    public void Aranan_tip_uyusmazsa_sifir()
    {
        var ilan = Ilan();
        Assert.True(_s.Puanla(new Musteri { ArananTip = ilan.Tip }, ilan) == 100);
        Assert.Equal(0, _s.Puanla(new Musteri { ArananTip = IlanTipi.Arsa }, ilan));
    }

    [Fact]
    public void Puan_her_zaman_0_100_arasinda()
    {
        foreach (var f in new[] { 1m, 1_000m, 5_000_000m, 1_000_000_000m })
            foreach (var o in new int?[] { null, 0, 4, 40 })
            {
                var p = _s.Puanla(Musteri(), Ilan(fiyat: f, oda: o));
                Assert.InRange(p, 0, 100);
            }
    }

    [Fact]
    public void Normalize_turkce_karakterleri_katlar() => Assert.Equal("istanbul", EslestirmeServisi.Normalize(" İSTANBUL "));
}
