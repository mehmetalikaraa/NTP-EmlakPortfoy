using Emlak.Data.Services;

namespace Emlak.Data.Tests;

public class AdresCozumleyiciTestleri
{
    [Fact]
    public void Ayristir_Istanbul_IlIlceMahalleSokakBulur()
    {
        var json = """{"address":{"road":"Moda Caddesi","suburb":"Caferağa Mahallesi","city_district":"Kadıköy","province":"İstanbul","country":"Türkiye"}}""";
        var a = AdresCozumleyici.Ayristir(json);
        Assert.NotNull(a);
        Assert.Equal("İstanbul", a!.Il);
        Assert.Equal("Kadıköy", a.Ilce);
        Assert.Equal("Caferağa", a.Mahalle);
        Assert.Equal("Moda Caddesi", a.Sokak);
    }

    [Fact]
    public void Ayristir_AdresYoksa_NullDoner() =>
        Assert.Null(AdresCozumleyici.Ayristir("""{"error":"Unable to geocode"}"""));
}
