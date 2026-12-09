using System.Net;
using System.Net.Http.Json;
using Emlak.Shared;

namespace Emlak.Api.Tests;

[Collection("api")]
public class GirisTests
{
    private readonly ApiFactory _f;
    public GirisTests(ApiFactory f) { _f = f; }

    [Fact]
    public async Task Dogru_bilgilerle_token_doner_ve_token_ile_korumali_uca_erisilir()
    {
        var c = _f.CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/login", new GirisDto("admin", ApiFactory.AdminSifre), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var t = await r.Content.ReadFromJsonAsync<TokenDto>(ApiFactory.Json);
        Assert.False(string.IsNullOrWhiteSpace(t!.Token));
        Assert.True(t.BitisUtc > DateTime.UtcNow);

        var auth = await _f.GirisliIstemciAsync();
        Assert.Equal(HttpStatusCode.OK, (await auth.GetAsync("/api/ilanlar")).StatusCode);
    }

    [Theory]
    [InlineData("admin", "yanlis")]
    [InlineData("yok", ApiFactory.AdminSifre)]
    public async Task Yanlis_bilgilerle_401(string kullanici, string sifre)
    {
        var r = await _f.CreateClient().PostAsJsonAsync("/api/auth/login", new GirisDto(kullanici, sifre), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        Assert.Contains("hatalı", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Bos_alanlar_400()
    {
        var r = await _f.CreateClient().PostAsJsonAsync("/api/auth/login", new { kullaniciAdi = "", sifre = "" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Theory]
    [InlineData("/api/ilanlar")] [InlineData("/api/musteriler")] [InlineData("/api/randevular")] [InlineData("/api/panel")]
    [InlineData("/api/portfoyler")] [InlineData("/api/musait-saatler")] [InlineData("/api/ev-sahipleri")]
    public async Task Token_olmadan_korumali_uclar_401(string yol) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _f.CreateClient().GetAsync(yol)).StatusCode);

    [Fact]
    public async Task Gecersiz_token_401()
    {
        var c = _f.CreateClient();
        c.DefaultRequestHeaders.Authorization = new("Bearer", "abc.def.ghi");
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/ilanlar")).StatusCode);
    }
}
