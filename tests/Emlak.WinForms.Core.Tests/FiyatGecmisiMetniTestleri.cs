using Emlak.Data.Models;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Core.Tests;

public class FiyatGecmisiMetniTestleri
{
    [Fact]
    public void Dusus_ve_artis_yazilir()
    {
        var d = new[]
        {
            new FiyatDegisimi { EskiFiyat = 1_000_000, YeniFiyat = 900_000, Tarih = new DateTime(2026, 5, 2, 9, 0, 0, DateTimeKind.Utc) },
            new FiyatDegisimi { EskiFiyat = 800_000, YeniFiyat = 1_000_000, Tarih = new DateTime(2026, 4, 1, 9, 0, 0, DateTimeKind.Utc) },
        };
        Assert.Equal("%10 düştü (02.05.2026) · Fiyat geçmişi", FiyatGecmisiMetni.Kisa(d));
        var satirlar = FiyatGecmisiMetni.Liste(d).Split(Environment.NewLine);
        Assert.Equal("02.05.2026 12:00   1.000.000 ₺ → 900.000 ₺   (%10 düştü)", satirlar[0]);
        Assert.EndsWith("(%25 arttı)", satirlar[1]);
        Assert.Equal("", FiyatGecmisiMetni.Kisa(Array.Empty<FiyatDegisimi>()));
    }
}
