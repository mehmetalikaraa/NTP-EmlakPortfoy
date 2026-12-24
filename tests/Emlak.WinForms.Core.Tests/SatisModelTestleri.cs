using Emlak.Data.Models;
using Emlak.Shared;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Core.Tests;

public class SatisModelTestleri
{
    [Fact]
    public void Komisyon_Onerilir_ElleGirilinceKorunur()
    {
        var m = new SatisKapatmaModeli(new Ilan { Id = 1, Tur = IlanTuru.Satilik, Fiyat = 5_000_000 });
        Assert.Equal(100_000, m.Komisyon);
        m.SonFiyat = 4_000_000;
        Assert.Equal(80_000, m.Komisyon);
        m.KomisyonGir(50_000);
        m.SonFiyat = 4_500_000;
        Assert.Equal(50_000, m.DtoOlustur().Komisyon);
        Assert.Equal(30_000, new SatisKapatmaModeli(new Ilan { Tur = IlanTuru.Kiralik, Fiyat = 30_000 }).Komisyon);
    }

    [Fact]
    public void Dogrula_EksikVeGelecekTarih()
    {
        var m = new SatisKapatmaModeli(new Ilan { Tur = IlanTuru.Kiralik, Fiyat = 0 }) { Tarih = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3) };
        Assert.Equal(3, m.Dogrula().Count);
    }

    [Fact]
    public void Satir_AyrintidaPazarlikFarkiniGosterir()
    {
        var s = new SatisSatiri(new Satis { IlanBaslik = "Daire", Tur = IlanTuru.Satilik, AliciAd = "Ali", ListeFiyati = 1_000_000, SonFiyat = 950_000, Komisyon = 19_000, Tarih = new(2026, 1, 5) });
        Assert.Contains("(-50.000 ₺)", s.Ayrinti);
        Assert.Contains("05.01.2026", s.Ayrinti);
    }
}
