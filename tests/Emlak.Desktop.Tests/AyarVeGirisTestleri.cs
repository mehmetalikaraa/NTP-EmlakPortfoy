using System.Net;
using Emlak.Desktop.Core.Services;
using Emlak.Desktop.Core.ViewModels;
using Emlak.Shared;

namespace Emlak.Desktop.Tests;

public class AyarVeGirisTestleri
{
    [Fact]
    public void Ayarlar_JSON_olarak_kaydedilir_ve_geri_okunur()
    {
        using var o = new Ortam(false);
        var depo = new AyarDeposu(Path.Combine(o.Klasor, "alt", "ayarlar.json"));
        depo.Kaydet(new UygulamaAyarlari { ApiAdresi = "http://10.0.0.5:5080", SonKullanici = "admin" });
        var a = depo.Yukle();
        Assert.Equal("http://10.0.0.5:5080", a.ApiAdresi);
        Assert.Equal("admin", a.SonKullanici);
        Assert.Contains("apiAdresi", File.ReadAllText(depo.DosyaYolu), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Eski_varsayilan_5235_kayitli_ise_yeni_varsayilana_cevrilir()
    {
        using var o = new Ortam(false);
        var depo = new AyarDeposu(Path.Combine(o.Klasor, "eski", "ayarlar.json"));
        depo.Kaydet(new UygulamaAyarlari { ApiAdresi = "http://localhost:5235", SonKullanici = "admin" });
        Assert.Equal(AyarDeposu.VarsayilanAdres, depo.Yukle().ApiAdresi);
    }

    [Fact]
    public void Eksik_veya_bozuk_ayar_dosyasi_varsayilana_duser()
    {
        using var o = new Ortam(false);
        var yol = Path.Combine(o.Klasor, "bozuk.json");
        Directory.CreateDirectory(o.Klasor);
        Assert.Equal(AyarDeposu.VarsayilanAdres, new AyarDeposu(yol).Yukle().ApiAdresi);
        File.WriteAllText(yol, "{ bozuk");
        Assert.Equal(AyarDeposu.VarsayilanAdres, new AyarDeposu(yol).Yukle().ApiAdresi);
    }

    [Theory]
    [InlineData("localhost:5080", "http://localhost:5080")]
    [InlineData(" https://emlak.site/ ", "https://emlak.site")]
    [InlineData("", null)]
    [InlineData("ftp://x", null)]
    public void Adres_duzeltme(string girdi, string? beklenen) => Assert.Equal(beklenen, AyarDeposu.AdresDuzelt(girdi));

    [Fact]
    public async Task Basarili_giris_adresi_kaydeder_ve_geri_cagirir()
    {
        using var o = new Ortam(false);
        o.Handler.Json(HttpMethod.Post, "/api/auth/login", new TokenDto("t", DateTime.UtcNow.AddHours(1), "Emlakçı"));
        bool girdi = false;
        var vm = new LoginViewModel(o.Baglam, () => girdi = true) { ApiAdresi = "yeni-sunucu:9000", KullaniciAdi = "admin", Sifre = "admin123" };
        await vm.GirisYapAsync();

        Assert.True(girdi);
        Assert.Equal("http://yeni-sunucu:9000", o.Api.Adres);
        Assert.Equal("http://yeni-sunucu:9000", o.Baglam.AyarDeposu.Yukle().ApiAdresi);
        Assert.Equal("admin", o.Baglam.AyarDeposu.Yukle().SonKullanici);
        Assert.DoesNotContain("admin123", File.ReadAllText(o.Baglam.AyarDeposu.DosyaYolu)); // şifre diske yazılmaz
        Assert.Equal("", vm.Sifre);
    }

    [Fact]
    public async Task Hatali_giris_satir_ici_hata_gosterir_ve_ilerlemez()
    {
        using var o = new Ortam(false);
        o.Handler.Problem(HttpMethod.Post, "/api/auth/login", HttpStatusCode.Unauthorized, "Kullanıcı adı veya şifre hatalı.");
        bool girdi = false;
        var vm = new LoginViewModel(o.Baglam, () => girdi = true) { KullaniciAdi = "admin", Sifre = "yanlis" };
        await vm.GirisYapAsync();
        Assert.False(girdi);
        Assert.Equal("Kullanıcı adı veya şifre hatalı.", vm.HataMetni);
    }

    [Fact]
    public async Task Bos_alanlarla_istek_atilmaz()
    {
        using var o = new Ortam(false);
        var vm = new LoginViewModel(o.Baglam, () => { }) { KullaniciAdi = "", Sifre = "" };
        await vm.GirisYapAsync();
        Assert.Empty(o.Handler.Istekler);
        Assert.NotNull(vm.HataMetni);
    }

    [Fact]
    public async Task Oturum_dolunca_401_giris_ekranina_dondurur()
    {
        using var o = new Ortam();
        o.Handler.Problem(HttpMethod.Get, "/api/panel", HttpStatusCode.Unauthorized, "x");
        bool sonlandi = false;
        o.Baglam.OturumSonlandi += () => sonlandi = true;
        await new PanelViewModel(o.Baglam).YukleAsync();
        Assert.True(sonlandi);
        Assert.False(o.Api.GirisYapildi);
        Assert.Single(o.Ui.Hatalar);
    }

    [Fact]
    public async Task UygulamaViewModel_giris_sonrasi_kabuga_gecer()
    {
        using var o = new Ortam(false);
        o.Handler.Json(HttpMethod.Post, "/api/auth/login", new TokenDto("t", DateTime.UtcNow.AddHours(1), "Emlakçı"));
        o.Handler.Json(HttpMethod.Get, "/api/panel", new PanelDto(new(), 0, 0, 0, new(), new(), new()));
        var app = new UygulamaViewModel(o.Baglam);
        var login = Assert.IsType<LoginViewModel>(app.Aktif);
        login.KullaniciAdi = "admin"; login.Sifre = "p";
        await login.GirisYapAsync();
        var kabuk = Assert.IsType<KabukViewModel>(app.Aktif);
        Assert.Equal(6, kabuk.Sayfalar.Count);
        kabuk.CikisCommand.Execute(null);
        Assert.IsType<LoginViewModel>(app.Aktif);
        Assert.False(o.Api.GirisYapildi);
    }
}
