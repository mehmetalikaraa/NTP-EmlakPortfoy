using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;

namespace Emlak.Data.Tests;

public class WhatsAppTestleri
{
    [Theory]
    [InlineData("0532 111 22 33", "905321112233")]
    [InlineData("532 111 22 33", "905321112233")]
    [InlineData("+90 (532) 111-22-33", "905321112233")]
    [InlineData("90 532 111 22 33", "905321112233")]
    [InlineData("0090 532 111 22 33", "905321112233")]
    [InlineData("+90 0532 111 22 33", "905321112233")]
    [InlineData("0212 555 66 77", "902125556677")]
    [InlineData("+49 151 12345678", "4915112345678")]
    [InlineData("0532 111 22", null)]
    [InlineData("+90 532 111", null)]
    [InlineData("yok", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Uluslararasi_NumaraYazimlariniCevirir(string? girdi, string? beklenen) =>
        Assert.Equal(beklenen, TelefonNumarasi.Uluslararasi(girdi));

    [Fact]
    public void Baglanti_MesajiKacislar_GecersizNumaradaNull()
    {
        Assert.Equal("https://wa.me/905321112233?text=Fiyat%3A%205%20%26%20%C3%A7ok%0Aiyi", WhatsApp.Baglanti("0532 111 22 33", "Fiyat: 5 & çok\niyi"));
        Assert.Equal("https://wa.me/905321112233", WhatsApp.Baglanti("0532 111 22 33"));
        Assert.Null(WhatsApp.Baglanti("123", "x"));
    }

    [Fact]
    public void IlanMesaji_BaslikFiyatVeLinkIcerir()
    {
        var ilan = new Ilan { Baslik = "Deniz manzaralı", Tur = IlanTuru.Satilik, OdaSayisi = "3+1", M2 = 1200, Il = "İstanbul", Ilce = "Kadıköy", Fiyat = 6_500_000 };
        var m = WhatsApp.IlanMesaji(" Ayşe ", ilan, "https://site/i/abc");
        Assert.StartsWith("Merhaba Ayşe,", m);
        Assert.Contains("Satılık · 3+1 · 1.200 m² · Kadıköy / İstanbul", m);
        Assert.Contains("6.500.000 ₺", m);
        Assert.EndsWith("https://site/i/abc", m);
    }

    [Fact]
    public void RandevuMesaji_YerelSaatVeDurumaGoreCumle()
    {
        var utc = new DateTime(2027, 1, 5, 22, 30, 0, DateTimeKind.Utc); // Türkiye'de 6 Ocak 01:30
        Assert.Contains("6 Ocak Çarşamba saat 01:30 randevunuz onaylandı.", WhatsApp.RandevuMesaji("Ali", "Daire", utc, RandevuDurumu.Onaylandi));
        Assert.DoesNotContain("onaylandı", WhatsApp.RandevuMesaji("Ali", "Daire", utc, RandevuDurumu.Bekliyor));
        Assert.DoesNotContain("onaylandı", WhatsApp.RandevuMesaji("Ali", "Daire", utc, RandevuDurumu.Iptal));
    }
}
