using Emlak.Shared;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Core.Tests;

public class BildirimTestleri
{
    private static readonly DateTime Simdi = new(2025, 3, 5, 10, 0, 0, DateTimeKind.Unspecified);

    // Türkiye saati sabit UTC+3: test makinenin saat diliminden bağımsız kalır.
    private static DateTime Utc(DateTime yerel) => DateTime.SpecifyKind(yerel.AddHours(-3), DateTimeKind.Utc);

    private static RandevuSatiri Randevu(int id, int ilanId, RandevuDurumu durum, DateTime yerelBaslangic) =>
        new(new RandevuDto(id, ilanId, $"İlan {ilanId}", null, $"Kişi {id}", "555",
            Utc(yerelBaslangic), Utc(yerelBaslangic.AddMinutes(30)), durum, null, DateTime.UtcNow));

    [Fact]
    public void TarihiGecenBekleyenTalep_BildirimUretmez() =>
        Assert.Empty(BildirimOlusturucu.Olustur(new[] { Randevu(1, 1, RandevuDurumu.Bekliyor, Simdi.AddDays(-3)) }, Array.Empty<IlanIlgiDto>(), Simdi));

    [Fact]
    public void BugunkuOnayliBekleyenVeIlgiliIlan_HedefiyleBildirimUretir()
    {
        var randevular = new[]
        {
            Randevu(1, 1, RandevuDurumu.Onaylandi, Simdi.AddHours(2)),
            Randevu(2, 2, RandevuDurumu.Bekliyor, Simdi.AddDays(2)),
            Randevu(3, 9, RandevuDurumu.Reddedildi, Simdi.AddHours(3)),
        };
        var ilgi = new[]
        {
            new IlanIlgiDto(1, "A", 50, 2),   // randevusu var
            new IlanIlgiDto(3, "B", 40, 1),   // ilgi var, randevu yok
            new IlanIlgiDto(4, "C", 3, 0),    // ilgi az
            new IlanIlgiDto(9, "D", 25, 0),   // yalnızca reddedilmiş randevu var
        };

        var liste = BildirimOlusturucu.Olustur(randevular, ilgi, Simdi);

        Assert.Equal(new[] { BildirimTuru.Randevu, BildirimTuru.Talep, BildirimTuru.Ilan }, liste.Select(b => b.Tur));
        Assert.Equal(new[]
        {
            new KayitHedefi(HedefSayfa.OnayliRandevular, 1),
            new KayitHedefi(HedefSayfa.BekleyenRandevular, 2),
            new KayitHedefi(HedefSayfa.Ilanlar)
        }, liste.Select(b => b.Hedef));
        // Randevu almayan ilanlar (3 ve 9) tek satırda özetlenir.
        Assert.Equal("2 ilan ilgi görüyor ama randevu almıyor", liste[2].Baslik);
        Assert.Equal("En çok bakılan: B (40 görüntülenme)", liste[2].Aciklama);
    }

    [Fact]
    public void RandevuAlmayanTekIlan_DogrudanOIlanaGoturur()
    {
        var b = Assert.Single(BildirimOlusturucu.Olustur(Array.Empty<RandevuSatiri>(), new[] { new IlanIlgiDto(3, "B", 40, 1) }, Simdi));
        Assert.Equal(new KayitHedefi(HedefSayfa.Ilanlar, 3), b.Hedef);
        Assert.Equal("B (40 görüntülenme)", b.Aciklama);
    }

    [Fact]
    public void SessizBildirim_ListedeKalirAmaRozeteKatilmaz()
    {
        var takip = new BildirimTakibi();
        takip.Guncelle(BildirimOlusturucu.Olustur(Array.Empty<RandevuSatiri>(), new[] { new IlanIlgiDto(3, "B", 40, 1) }, Simdi));
        Assert.Single(takip.Bildirimler);
        Assert.Equal(0, takip.OkunmamisSayisi);
        Assert.False(takip.Okunmamis(takip.Bildirimler[0]));
    }

    [Fact]
    public void GunuGelenAramalar_TaleptenSonraIlgiUyarisindanOnceGelir()
    {
        GorusmeDto Arama(int id, int gun, bool tamam = false) =>
            new(id, id, $"Müşteri {id}", "0541", GorusmeTuru.Arama, Utc(Simdi), "Fiyat soracak", DateOnly.FromDateTime(Simdi).AddDays(gun), tamam);

        var liste = BildirimOlusturucu.Olustur(new[] { Randevu(2, 2, RandevuDurumu.Bekliyor, Simdi.AddDays(2)) }, new[] { new IlanIlgiDto(3, "B", 40, 1) }, Simdi,
            new[] { Arama(1, 0), Arama(2, -1), Arama(3, 1), Arama(4, 0, tamam: true) });

        Assert.Equal(new[] { "talep:2", "arama:2", "arama:1", "ilan-ozeti" }, liste.Select(b => b.Anahtar));
        Assert.Equal("Ara: Müşteri 1", liste[2].Baslik);
        Assert.Equal(new KayitHedefi(HedefSayfa.Musteriler, 1), liste[2].Hedef);
        Assert.Equal("Bugün aranacak · 0541 · Fiyat soracak", liste[2].Aciklama);
        Assert.StartsWith("04.03.2025 günü aranacaktı", liste[1].Aciklama);
    }

    [Fact]
    public void BitmisRandevuVeBosVeri_BildirimUretmez()
    {
        var bitmis = Randevu(1, 1, RandevuDurumu.Onaylandi, Simdi.AddHours(-3));
        Assert.Empty(BildirimOlusturucu.Olustur(new[] { bitmis }, Array.Empty<IlanIlgiDto>(), Simdi));
    }

    [Fact]
    public void Takip_ListeAcilincaOkunurYeniBildirimSayaciArttirir()
    {
        var takip = new BildirimTakibi();
        var hedef = new KayitHedefi(HedefSayfa.BekleyenRandevular);
        var a = new Bildirim("a", BildirimTuru.Talep, "A", "", hedef);
        var b = new Bildirim("b", BildirimTuru.Randevu, "B", "", hedef);
        takip.Guncelle(new[] { a, b });
        Assert.Equal(2, takip.OkunmamisSayisi);

        takip.HepsiniOkunduYap();
        Assert.Equal(0, takip.OkunmamisSayisi);

        takip.Guncelle(new[] { a, b, new Bildirim("c", BildirimTuru.Talep, "C", "", hedef) });
        Assert.Equal(1, takip.OkunmamisSayisi);
    }
}
