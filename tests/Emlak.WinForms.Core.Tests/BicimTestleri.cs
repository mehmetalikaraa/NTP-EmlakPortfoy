using Emlak.Shared;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Core.Tests;

public class BicimTestleri
{
    [Fact]
    public void Para_TurkceBinlikAyiracIleYazar() => Assert.Equal("1.250.000 ₺", Bicimlendirici.Para(1_250_000m));

    [Fact]
    public void Para_NullIseTire() => Assert.Equal("-", Bicimlendirici.Para((decimal?)null));

    [Theory]
    [InlineData("3+1", "3+1")]
    [InlineData("  2+1 ", "2+1")]
    [InlineData(null, "-")]
    [InlineData("", "-")]
    public void Oda_Bicimler(string? girdi, string beklenen) => Assert.Equal(beklenen, Bicimlendirici.Oda(girdi));

    [Fact]
    public void Metrekare_Bicimler()
    {
        Assert.Equal("1.200 m²", Bicimlendirici.Metrekare(1200));
        Assert.Equal("-", Bicimlendirici.Metrekare(null));
    }

    [Fact]
    public void TarihSaat_UtcyiTurkiyeSaatineCevirir() =>
        Assert.Equal("05.03.2025 12:30", Bicimlendirici.TarihSaat(new DateTime(2025, 3, 5, 9, 30, 0, DateTimeKind.Utc)));

    [Theory]
    [InlineData(null, null, "-")]
    [InlineData(3, 4, "3-4 oda")]
    [InlineData(3, 3, "3 oda")]
    [InlineData(2, null, "en az 2 oda")]
    [InlineData(null, 5, "en çok 5 oda")]
    public void Aralik_Tamsayi(int? min, int? max, string beklenen) => Assert.Equal(beklenen, Bicimlendirici.Aralik(min, max, "oda"));

    [Fact]
    public void Aralik_Tutar()
    {
        Assert.Equal("1.000 ₺ - 2.000 ₺", Bicimlendirici.Aralik(1000m, 2000m));
        Assert.Equal("en çok 500 ₺", Bicimlendirici.Aralik((decimal?)null, 500m));
        Assert.Equal("-", Bicimlendirici.Aralik((decimal?)null, (decimal?)null));
    }

    [Fact]
    public void Etiketler_TurkceMetinVeFiltreler()
    {
        Assert.Equal("Satılık", Etiketler.Tur(IlanTuru.Satilik));
        Assert.Equal("İşyeri", Etiketler.Tip(IlanTipi.Isyeri));
        Assert.Equal("Kiralandı", Etiketler.Durum(IlanDurumu.Kiralandi));
        var f = Etiketler.DurumFiltreleri();
        Assert.Equal(5, f.Count);
        Assert.Null(f[0].Deger);
        Assert.Equal("Hepsi", f[0].ToString());
    }
}

public class GirdiAyristiriciTestleri
{
    [Theory]
    [InlineData("1.250.000", 1250000)]
    [InlineData("1.250.000,50", 1250000.50)]
    [InlineData("2500 ₺", 2500)]
    [InlineData("  3,5 ", 3.5)]
    public void Ondalik_TrKurallariylaAyristirir(string girdi, double beklenen) =>
        Assert.Equal((decimal)beklenen, GirdiAyristirici.Ondalik(girdi, "Fiyat"));

    [Fact]
    public void Ondalik_BosNullGecersizHata()
    {
        Assert.Null(GirdiAyristirici.Ondalik("  ", "Fiyat"));
        var h = Assert.Throws<FormHatasi>(() => GirdiAyristirici.Ondalik("abc", "Fiyat"));
        Assert.Contains("Fiyat", h.Message);
    }

    [Fact]
    public void Tamsayi_Ayristirir()
    {
        Assert.Equal(120, GirdiAyristirici.Tamsayi(" 120 ", "m²"));
        Assert.Null(GirdiAyristirici.Tamsayi(null, "m²"));
        Assert.Throws<FormHatasi>(() => GirdiAyristirici.Tamsayi("1,5", "m²"));
    }

    [Theory]
    [InlineData("3+1", "3+1")]
    [InlineData(" 3 + 1 ", "3+1")]
    [InlineData("2", "2")]
    [InlineData("", null)]
    public void OdaSayisi_Gecerli(string girdi, string? beklenen) => Assert.Equal(beklenen, GirdiAyristirici.OdaSayisi(girdi));

    [Theory]
    [InlineData("3+")]
    [InlineData("üç artı bir")]
    [InlineData("3+1+1")]
    public void OdaSayisi_GecersizHata(string girdi) => Assert.Throws<FormHatasi>(() => GirdiAyristirici.OdaSayisi(girdi));

    [Fact]
    public void Saat_Ayristirir()
    {
        Assert.Equal(new TimeOnly(9, 30), GirdiAyristirici.Saat("9:30", "Başlangıç"));
        Assert.Throws<FormHatasi>(() => GirdiAyristirici.Saat("25:00", "Başlangıç"));
    }
}
