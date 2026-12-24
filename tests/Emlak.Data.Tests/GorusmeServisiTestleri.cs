using Emlak.Data.Hatalar;
using Emlak.Data.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Tests;

public class GorusmeServisiTestleri : VeritabaniTestiTabani
{
    private sealed class SabitSaat : TimeProvider
    {
        public DateTimeOffset An { get; set; }
        public override DateTimeOffset GetUtcNow() => An;
    }

    // 5 Mart 2025, Türkiye saatiyle 12:00
    private readonly SabitSaat _saat = new() { An = new DateTimeOffset(2025, 3, 5, 9, 0, 0, TimeSpan.Zero) };
    private static readonly DateOnly Bugun = new(2025, 3, 5);

    public GorusmeServisiTestleri(VeritabaniFixture vt) : base(vt) { }

    private GorusmeServisi Servis => new(Kapsam.Db, _saat);

    private async Task<int> MusteriAsync(string ad = "Ali Veli") =>
        (await Kapsam.Musteriler.OlusturAsync(new MusteriDto { AdSoyad = ad, Telefon = "0541" })).Id;

    private static GorusmeKaydetDto Arama(DateOnly? sonraki = null, string? not = "Konuştuk") => new() { Not = not, SonrakiArama = sonraki };

    [Fact]
    public async Task Ekle_ve_listele_yeniden_eskiye()
    {
        var m = await MusteriAsync();
        await Servis.EkleAsync(m, new GorusmeKaydetDto { Tur = GorusmeTuru.Ziyaret, Not = "  Evi gezdi  ", Tarih = new DateTime(2025, 3, 1, 9, 0, 0, DateTimeKind.Utc) });
        await Servis.EkleAsync(m, Arama());

        var liste = await Servis.ListeleAsync(m);
        Assert.Equal(new[] { GorusmeTuru.Arama, GorusmeTuru.Ziyaret }, liste.Select(g => g.Tur));
        Assert.Equal(_saat.An.UtcDateTime, liste[0].Tarih);
        Assert.Equal("Evi gezdi", liste[1].Not);
        Assert.Equal("Ali Veli", liste[0].ToDto().MusteriAdi);
    }

    [Fact]
    public async Task Hatirlatma_bugun_ve_gecmis_gelir_gelecek_ve_tamamlanan_gelmez()
    {
        var gecmis = await MusteriAsync("Geçmiş");
        var bugun = await MusteriAsync("Bugün");
        var gelecek = await MusteriAsync("Gelecek");
        var biten = await MusteriAsync("Biten");
        await Servis.EkleAsync(bugun, Arama(Bugun));
        await Servis.EkleAsync(gelecek, Arama(Bugun.AddDays(1)));
        await Servis.HatirlatmaTamamlaAsync((await Servis.EkleAsync(biten, Arama(Bugun))).Id);
        _saat.An = _saat.An.AddDays(-3);
        await Servis.EkleAsync(gecmis, Arama(Bugun.AddDays(-2)));
        _saat.An = _saat.An.AddDays(3);

        Assert.Equal(new[] { "Geçmiş", "Bugün" }, (await Servis.BekleyenAramalarAsync()).Select(g => g.Musteri!.AdSoyad));
    }

    [Fact]
    public async Task Gun_siniri_turkiye_saatine_gore()
    {
        var m = await MusteriAsync();
        _saat.An = new DateTimeOffset(2025, 3, 5, 20, 59, 0, TimeSpan.Zero); // yerel 5 Mart 23:59
        await Servis.EkleAsync(m, Arama(Bugun.AddDays(1)));
        Assert.Empty(await Servis.BekleyenAramalarAsync());

        _saat.An = _saat.An.AddMinutes(1); // UTC hâlâ 5 Mart, yerel 6 Mart 00:00
        Assert.Single(await Servis.BekleyenAramalarAsync());
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis.EkleAsync(m, Arama(Bugun)));
    }

    [Fact]
    public async Task Yeni_gorusme_yalnizca_o_musterinin_acik_hatirlatmasini_kapatir()
    {
        var a = await MusteriAsync("A");
        var b = await MusteriAsync("B");
        await Servis.EkleAsync(a, Arama(Bugun));
        await Servis.EkleAsync(b, Arama(Bugun));
        await Servis.EkleAsync(a, Arama(Bugun.AddDays(7)));

        Assert.Equal(b, Assert.Single(await Servis.BekleyenAramalarAsync()).MusteriId);
        Assert.Equal(new[] { false, true }, (await Servis.ListeleAsync(a)).Select(g => g.HatirlatmaTamam));
    }

    [Fact]
    public async Task Gecersiz_girisler_reddedilir_ve_eski_hatirlatma_acik_kalir()
    {
        var m = await MusteriAsync();
        await Servis.EkleAsync(m, Arama(Bugun));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis.EkleAsync(m, Arama(Bugun.AddDays(-1))));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis.EkleAsync(m, new GorusmeKaydetDto { Tur = GorusmeTuru.Not, Not = " " }));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis.EkleAsync(m, new GorusmeKaydetDto { Tur = (GorusmeTuru)99 }));
        await Assert.ThrowsAsync<DogrulamaHatasi>(() => Servis.EkleAsync(m, new GorusmeKaydetDto { Tarih = _saat.An.UtcDateTime.AddDays(1) }));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => Servis.EkleAsync(9999, Arama()));
        Assert.Single(await Servis.BekleyenAramalarAsync());
    }

    [Fact]
    public async Task Baska_emlakcinin_gorusmeleri_gorunmez_ve_degistirilemez()
    {
        var m = await MusteriAsync();
        var g = await Servis.EkleAsync(m, Arama(Bugun));
        await using var db = Vt.Fabrika.ContextFactory.CreateDbContext();
        db.AktifEmlakciId = (await Vt.EmlakciAcAsync("emlakci2", "İkinci")).Id;
        var diger = new GorusmeServisi(db, _saat);

        Assert.Empty(await diger.BekleyenAramalarAsync());
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => diger.ListeleAsync(m));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => diger.EkleAsync(m, Arama()));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => diger.SilAsync(g.Id));
        await Assert.ThrowsAsync<KayitBulunamadiHatasi>(() => diger.HatirlatmaTamamlaAsync(g.Id));
        Assert.Single(await Servis.BekleyenAramalarAsync());
    }

    [Fact]
    public async Task Silme_gorusmeyi_musteri_silme_tum_gecmisi_kaldirir()
    {
        var m = await MusteriAsync();
        var ilk = await Servis.EkleAsync(m, Arama());
        await Servis.EkleAsync(m, Arama(Bugun));
        await Servis.SilAsync(ilk.Id);
        Assert.Single(await Servis.ListeleAsync(m));

        using var k = Vt.Fabrika.Olustur(); // görüşmeler izlenmezken: silmeyi veritabanı kısıtı yapar
        await k.Musteriler.SilAsync(m);
        Assert.Equal(0, await k.Db.Gorusmeler.CountAsync());
    }
}
