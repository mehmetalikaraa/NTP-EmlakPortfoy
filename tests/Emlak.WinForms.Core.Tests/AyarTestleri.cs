using Emlak.WinForms.Core.Ayarlar;

namespace Emlak.WinForms.Core.Tests;

public class AyarTestleri : IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), "emlak-wf-" + Guid.NewGuid().ToString("N"));
    private string Dosya => Path.Combine(_klasor, "alt", "winforms.json");

    public void Dispose() { if (Directory.Exists(_klasor)) Directory.Delete(_klasor, true); }

    [Fact]
    public void BaglantiDizesi_OzelKarakterliParolayiKacirir()
    {
        var a = new BaglantiAyarlari { Sunucu = "db.local", Port = 5433, Veritabani = "emlak", Kullanici = "ali", Parola = "p;a=ss'w\"d" };
        var geri = BaglantiAyarlari.DizedenOku(a.BaglantiDizesiOlustur());
        Assert.NotNull(geri);
        Assert.Equal("db.local", geri!.Sunucu);
        Assert.Equal(5433, geri.Port);
        Assert.Equal("p;a=ss'w\"d", geri.Parola);
    }

    [Theory]
    [InlineData("", 5432, "d", "u")]
    [InlineData("h", 0, "d", "u")]
    [InlineData("h", 70000, "d", "u")]
    [InlineData("h", 5432, " ", "u")]
    [InlineData("h", 5432, "d", "")]
    public void Dogrula_EksikAlanlariBildirir(string sunucu, int port, string db, string kul)
    {
        var a = new BaglantiAyarlari { Sunucu = sunucu, Port = port, Veritabani = db, Kullanici = kul };
        Assert.Single(a.Dogrula());
    }

    [Fact]
    public void DizedenOku_BosVeyaBozuksaNull()
    {
        Assert.Null(BaglantiAyarlari.DizedenOku(null));
        Assert.Null(BaglantiAyarlari.DizedenOku("  "));
        Assert.Null(BaglantiAyarlari.DizedenOku("bu=gecersiz;anahtar=yok;"));
    }

    [Fact]
    public void Kaydet_ParolayiYalnizcaIstenirseYazar()
    {
        var depo = new BaglantiAyarDeposu(Dosya, _ => null);
        var ayar = new BaglantiAyarlari { Veritabani = "emlak", Kullanici = "u", Parola = "gizli" };

        depo.Kaydet(ayar, parolayiKaydet: false);
        Assert.DoesNotContain("gizli", File.ReadAllText(Dosya));
        Assert.Equal("", depo.Yukle()!.Parola);

        depo.Kaydet(ayar, parolayiKaydet: true);
        Assert.Equal("gizli", depo.Yukle()!.Parola);
    }

    [Fact]
    public void Yukle_DosyaYoksaVeyaBozuksaNull()
    {
        var depo = new BaglantiAyarDeposu(Dosya, _ => null);
        Assert.Null(depo.Yukle());
        Directory.CreateDirectory(Path.GetDirectoryName(Dosya)!);
        File.WriteAllText(Dosya, "{bozuk json");
        Assert.Null(depo.Yukle());
    }

    [Fact]
    public void BaglantiDizesiniCoz_OrtamDegiskeniOnceliklidir()
    {
        var depo = new BaglantiAyarDeposu(Dosya, ad => ad == "EMLAK_DB" ? "Host=ortam;Database=x;Username=y" : null);
        depo.Kaydet(new BaglantiAyarlari { Sunucu = "dosya", Veritabani = "d", Kullanici = "u" }, true);
        Assert.Equal("Host=ortam;Database=x;Username=y", depo.BaglantiDizesiniCoz());
    }

    [Fact]
    public void BaglantiDizesiniCoz_OrtamYoksaDosyadanUretir()
    {
        var depo = new BaglantiAyarDeposu(Dosya, _ => null);
        Assert.Null(depo.BaglantiDizesiniCoz());
        depo.Kaydet(new BaglantiAyarlari { Sunucu = "dosya", Veritabani = "d", Kullanici = "u", Parola = "p" }, true);
        var dize = depo.BaglantiDizesiniCoz();
        Assert.NotNull(dize);
        Assert.Equal("dosya", BaglantiAyarlari.DizedenOku(dize)!.Sunucu);
    }

    [Fact]
    public void BaglantiDizesiniCoz_GecersizDosyaAyariNullDoner()
    {
        var depo = new BaglantiAyarDeposu(Dosya, _ => null);
        depo.Kaydet(new BaglantiAyarlari { Sunucu = "", Veritabani = "d", Kullanici = "u" }, false);
        Assert.Null(depo.BaglantiDizesiniCoz());
    }
}
