using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Emlak.Data.Services;
using Emlak.Shared;

namespace Emlak.Api.Tests;

[Collection("api")]
public class GorusmeTests
{
    private readonly ApiFactory _f;
    public GorusmeTests(ApiFactory f) { _f = f; }

    private async Task<HttpClient> YeniEmlakciAsync()
    {
        var c = _f.CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/kayit", new KayitDto { KullaniciAdi = "g" + Guid.NewGuid().ToString("N")[..10], Sifre = "sifre123", AdSoyad = "Görüşen", Telefon = "0532 123 45 67" }, ApiFactory.Json);
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await r.Content.ReadFromJsonAsync<TokenDto>(ApiFactory.Json))!.Token);
        return c;
    }

    private static async Task<int> MusteriAsync(HttpClient c) =>
        (await (await c.PostAsJsonAsync("/api/musteriler", new MusteriDto { AdSoyad = "Ayşe", Telefon = "0555" }, ApiFactory.Json)).Content.ReadFromJsonAsync<MusteriDto>(ApiFactory.Json))!.Id;

    private static Task<List<GorusmeDto>?> BekleyenAsync(HttpClient c) => c.GetFromJsonAsync<List<GorusmeDto>>("/api/gorusmeler/bekleyen", ApiFactory.Json);

    [Fact]
    public async Task Ekle_listele_tamamla_sil()
    {
        var c = await YeniEmlakciAsync();
        var id = await MusteriAsync(c);
        var bugun = Zaman.YerelTarih(DateTime.UtcNow);
        var r = await c.PostAsJsonAsync($"/api/musteriler/{id}/gorusmeler", new { tur = "ziyaret", not = "Evi gezdi", sonrakiArama = bugun.ToString("yyyy-MM-dd") });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var g = (await r.Content.ReadFromJsonAsync<GorusmeDto>(ApiFactory.Json))!;
        Assert.Equal((GorusmeTuru.Ziyaret, bugun, "Ayşe"), (g.Tur, g.SonrakiArama!.Value, g.MusteriAdi));

        Assert.Equal(g.Id, Assert.Single((await BekleyenAsync(c))!).Id);
        Assert.Equal(HttpStatusCode.NoContent, (await c.PatchAsync($"/api/gorusmeler/{g.Id}/tamamla", null)).StatusCode);
        Assert.Empty((await BekleyenAsync(c))!);

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/gorusmeler/{g.Id}")).StatusCode);
        Assert.Empty((await c.GetFromJsonAsync<List<GorusmeDto>>($"/api/musteriler/{id}/gorusmeler", ApiFactory.Json))!);
    }

    [Fact]
    public async Task Gecersiz_istek_400_baskasinin_kaydi_404_oturumsuz_401()
    {
        var c = await YeniEmlakciAsync();
        var id = await MusteriAsync(c);
        var yol = $"/api/musteriler/{id}/gorusmeler";
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync(yol, new { tur = "arama", sonrakiArama = "2020-01-01" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync(yol, new { tur = "arama", not = new string('x', 2001) })).StatusCode);
        var g = (await (await c.PostAsJsonAsync(yol, new { tur = "arama" })).Content.ReadFromJsonAsync<GorusmeDto>(ApiFactory.Json))!;

        var diger = await YeniEmlakciAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await diger.GetAsync(yol)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await diger.PostAsJsonAsync(yol, new { tur = "arama" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await diger.DeleteAsync($"/api/gorusmeler/{g.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await diger.PatchAsync($"/api/gorusmeler/{g.Id}/tamamla", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _f.CreateClient().GetAsync(yol)).StatusCode);
    }
}
