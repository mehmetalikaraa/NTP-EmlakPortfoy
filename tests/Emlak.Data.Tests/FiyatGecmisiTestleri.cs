using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Tests;

public class FiyatKurallariTestleri
{
    private static readonly DateTime Simdi = new(2026, 6, 30, 12, 0, 0, DateTimeKind.Utc);
    private static FiyatDegisimi D(decimal eski, decimal yeni, int gunOnce) => new() { EskiFiyat = eski, YeniFiyat = yeni, Tarih = Simdi.AddDays(-gunOnce) };

    [Fact]
    public void Son_30_gundeki_dusus_eski_fiyat_ve_yuzde_verir() =>
        Assert.Equal(new FiyatDususu(5_000_000, 10), FiyatKurallari.Dusus(4_500_000, new[] { D(5_000_000, 4_500_000, 30) }, Simdi));

    [Fact]
    public void Eski_dusus_artis_ve_gecmissiz_ilan_etiket_almaz()
    {
        Assert.Null(FiyatKurallari.Dusus(90, new[] { D(100, 90, 31) }, Simdi));
        Assert.Null(FiyatKurallari.Dusus(110, new[] { D(100, 90, 5), D(90, 110, 1) }, Simdi));
        Assert.Null(FiyatKurallari.Dusus(100, Array.Empty<FiyatDegisimi>(), Simdi));
    }

    [Fact]
    public void Once_yukseltip_sonra_indirmek_indirim_sayilmaz()
    {
        Assert.Null(FiyatKurallari.Dusus(100, new[] { D(100, 130, 10), D(130, 100, 1) }, Simdi));
        Assert.Equal(new FiyatDususu(100, 5), FiyatKurallari.Dusus(95, new[] { D(130, 95, 1), D(100, 130, 10) }, Simdi));
    }

    [Fact]
    public void Kucuk_dusus_ve_guncel_fiyatla_uyusmayan_gecmis_etiket_almaz()
    {
        Assert.Null(FiyatKurallari.Dusus(999, new[] { D(1000, 999, 1) }, Simdi));
        Assert.Null(FiyatKurallari.Dusus(25_000, new[] { D(5_000_000, 4_000_000, 1) }, Simdi));
    }
}

public class FiyatGecmisiTestleri : VeritabaniTestiTabani
{
    public FiyatGecmisiTestleri(VeritabaniFixture vt) : base(vt) { }

    private Task<List<FiyatDegisimi>> Satirlar() => Kapsam.Db.FiyatGecmisi.AsNoTracking().OrderBy(f => f.Id).ToListAsync();

    [Fact]
    public async Task Yalnizca_fiyat_degisince_kayit_eklenir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan(fiyat: 2_000_000));
        await Kapsam.Ilanlar.GuncelleAsync(ilan.Id, YeniIlan("Yeni başlık", 2_000_000.00m));
        await Kapsam.Ilanlar.DurumDegistirAsync(ilan.Id, IlanDurumu.Pasif);
        Assert.Empty(await Satirlar());

        await Kapsam.Ilanlar.GuncelleAsync(ilan.Id, YeniIlan(fiyat: 1_800_000));
        await Kapsam.Ilanlar.GuncelleAsync(ilan.Id, YeniIlan(fiyat: 1_900_000));
        Assert.Equal(new[] { (2_000_000m, 1_800_000m), (1_800_000m, 1_900_000m) }, (await Satirlar()).Select(f => (f.EskiFiyat, f.YeniFiyat)));
    }

    [Fact]
    public async Task Satiliktan_kiraliga_gecis_fiyat_degisikligi_sayilmaz()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        await Kapsam.Ilanlar.GuncelleAsync(ilan.Id, YeniIlan(fiyat: 25_000, tur: IlanTuru.Kiralik));
        Assert.Empty(await Satirlar());
    }

    [Fact]
    public async Task Oturum_yokken_de_kaydedilir_ve_basarisiz_kayit_tekrarlaninca_cift_olmaz()
    {
        var a = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("A", 100));
        var b = await Kapsam.Ilanlar.OlusturAsync(YeniIlan("B", 100));
        await using var db = Vt.Fabrika.ContextFactory.CreateDbContext(); // AktifEmlakciId boş
        var ilan = await db.Ilanlar.FirstAsync(i => i.Id == a.Id);
        ilan.Fiyat = 90;
        ilan.HerkeseAcikKod = b.HerkeseAcikKod; // benzersizlik hatası: tüm kayıt geri alınır
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Empty(await Satirlar());

        ilan.HerkeseAcikKod = a.HerkeseAcikKod;
        ilan.Fiyat = 80;
        await db.SaveChangesAsync();
        db.SaveChanges();
        var tek = Assert.Single(await Satirlar());
        Assert.Equal((100m, 80m), (tek.EskiFiyat, tek.YeniFiyat));
    }

    [Fact]
    public async Task Gecmis_ve_analiz_ozeti_yalnizca_ilan_sahibine_aciktir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan(fiyat: 2_000_000));
        await Kapsam.Ilanlar.GuncelleAsync(ilan.Id, YeniIlan(fiyat: 1_800_000));
        Assert.Single(await new FiyatGecmisiServisi(Kapsam.Db).ListeleAsync(ilan.Id));
        Assert.Contains("%10 düşüş", (await new IlanAnaliziServisi(Kapsam.Db).AnalizEtAsync(ilan.Id)).Ozet);

        Vt.Fabrika.AktifEmlakciId = (await Vt.EmlakciAcAsync("emlakci2", "İkinci Emlakçı")).Id;
        using var diger = Vt.Fabrika.Olustur();
        await Assert.ThrowsAsync<YetkiHatasi>(() => new FiyatGecmisiServisi(diger.Db).ListeleAsync(ilan.Id));
        Assert.DoesNotContain("kez değişti", (await new IlanAnaliziServisi(diger.Db).AnalizEtAsync(ilan.Id)).Ozet);
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => new FiyatGecmisiServisi(diger.Db).ListeleAsync(999_999));
    }
}
