using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Core.Tests;

public class KalanSureTestleri
{
    private static readonly DateTime Simdi = new(2025, 3, 5, 10, 0, 0);

    [Theory]
    [InlineData(2, 3, 0, "2 gün 3 saat kaldı")]
    [InlineData(1, 0, 15, "1 gün kaldı")]
    [InlineData(0, 4, 30, "4 saat 30 dk kaldı")]
    [InlineData(0, 2, 0, "2 saat kaldı")]
    [InlineData(0, 0, 45, "45 dk kaldı")]
    public void Metin_Bicimler(int gun, int saat, int dk, string beklenen) =>
        Assert.Equal(beklenen, KalanSure.Metin(Simdi.AddDays(gun).AddHours(saat).AddMinutes(dk), Simdi));

    [Fact]
    public void Metin_GecmisVeKisaSureler()
    {
        Assert.Equal("Başladı / geçti", KalanSure.Metin(Simdi.AddMinutes(-5), Simdi));
        Assert.Equal("1 dakikadan az kaldı", KalanSure.Metin(Simdi.AddSeconds(30), Simdi));
    }
}
