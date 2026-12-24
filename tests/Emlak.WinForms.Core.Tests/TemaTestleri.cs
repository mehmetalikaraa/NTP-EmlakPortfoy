using Emlak.WinForms.Core.Ayarlar;

namespace Emlak.WinForms.Core.Tests;

public class TemaTestleri
{
    [Fact]
    public void Liste_VarsayilanlaBaslarTekrarsizVeKoyuTemaIcermez()
    {
        var adlar = TemaSecenekleri.Hepsi.Select(s => s.Deger).ToList();
        Assert.Equal(UygulamaTercihleri.VarsayilanTema, adlar[0]);
        Assert.Equal(adlar.Count, adlar.Distinct().Count());
        Assert.Equal(adlar.Count, TemaSecenekleri.Hepsi.Select(s => s.Etiket).Distinct().Count());
        Assert.DoesNotContain(adlar, a => a.Contains("Black") || a.Contains("Dark") || a.Contains("Contrast"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Office 2019 Black")]
    [InlineData("Visual Studio 2013 Dark")]
    [InlineData("Olmayan tema")]
    public void Gecerli_ListedeOlmayanTemadaVarsayilanaDoner(string? kayitli) =>
        Assert.Equal(UygulamaTercihleri.VarsayilanTema, TemaSecenekleri.Gecerli(kayitli));

    [Theory]
    [InlineData("Office 2019 White", "Office 2019 White")]
    [InlineData(" the bezier ", "The Bezier")]
    public void Gecerli_ListedekiTemayiKorur(string kayitli, string beklenen) =>
        Assert.Equal(beklenen, TemaSecenekleri.Gecerli(kayitli));
}
