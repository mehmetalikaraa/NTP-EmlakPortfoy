using Emlak.Data;
using Emlak.WinForms.Core.Ayarlar;
using Npgsql;

namespace Emlak.WinForms.Core.Tests;

public class BulutAyarTestleri : IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), "emlak-bulut-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_klasor)) Directory.Delete(_klasor, true); }

    [Fact]
    public void BulutJson_Cozulur_BozuksaNull()
    {
        var a = BulutAyarlari.Coz("""{ "veritabani": "Host=x", "siteAdresi": "https://site" }""");
        Assert.Equal("Host=x", a!.Veritabani);
        Assert.Equal("https://site", a.SiteAdresi);
        Assert.Null(BulutAyarlari.Coz("{ bozuk"));
        Assert.Null(BulutAyarlari.Coz("{}"));
        Assert.Null(BulutAyarlari.Coz(null));
    }

    [Fact]
    public void GomuluBaglanti_KayitliAyardanOnce_OrtamDegiskenindenSonra()
    {
        var dosya = Path.Combine(_klasor, "winforms.json");
        var kayitli = new BaglantiAyarDeposu(dosya, _ => null, () => "Host=bulut");
        kayitli.Kaydet(new BaglantiAyarlari { Sunucu = "localhost", Veritabani = "emlak", Kullanici = "u" }, false);
        Assert.Equal("Host=bulut", kayitli.BaglantiDizesiniCoz());

        var ortamli = new BaglantiAyarDeposu(dosya, _ => "Host=ortam", () => "Host=bulut");
        Assert.Equal("Host=ortam", ortamli.BaglantiDizesiniCoz());

        var gomulusuz = new BaglantiAyarDeposu(dosya, _ => null);
        Assert.Contains("localhost", gomulusuz.BaglantiDizesiniCoz());
    }

    [Fact]
    public void PostgresAdresi_NpgsqlBicimineCevrilir()
    {
        var b = new NpgsqlConnectionStringBuilder(BaglantiDizesi.Duzelt("postgresql://ali:p%40ss@ep-x-123.eu-central-1.aws.neon.tech/neondb?sslmode=require&channel_binding=require"));
        Assert.Equal("ep-x-123.eu-central-1.aws.neon.tech", b.Host);
        Assert.Equal(5432, b.Port);
        Assert.Equal("neondb", b.Database);
        Assert.Equal("ali", b.Username);
        Assert.Equal("p@ss", b.Password);
        Assert.Equal(SslMode.Require, b.SslMode);
        Assert.Equal("Host=h;Database=d", BaglantiDizesi.Duzelt(" Host=h;Database=d "));
    }
}
