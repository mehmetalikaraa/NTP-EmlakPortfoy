using System.Net;
using System.Net.Http.Json;
using Emlak.Shared;

namespace Emlak.Api.Tests;

[Collection("api")]
public class SatisTests
{
    private readonly ApiFactory _f;
    public SatisTests(ApiFactory f) { _f = f; }

    [Fact]
    public async Task Kapat_Listele_Kazanc_GeriAl()
    {
        var c = await _f.GirisliIstemciAsync();
        var ilan = await IlanTests.OlusturAsync(c, IlanTests.Yeni("Satılacak ilan"));
        var once = (await c.GetFromJsonAsync<KazancOzetiDto>("/api/kazanc?ay=3", ApiFactory.Json))!;
        Assert.Equal(3, once.Aylar.Count);
        var tarih = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        var dto = new SatisKapatDto { IlanId = ilan.Id, AliciAd = "Alıcı", SonFiyat = 900_000, Komisyon = 18_000, Tarih = tarih };

        var r = await c.PostAsJsonAsync("/api/satislar", dto, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var satis = (await r.Content.ReadFromJsonAsync<SatisDto>(ApiFactory.Json))!;
        var durum = (await c.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json))!.Durum;
        Assert.Contains(durum, new[] { IlanDurumu.Satildi, IlanDurumu.Kiralandi });

        Assert.Equal(HttpStatusCode.Conflict, (await c.PostAsJsonAsync("/api/satislar", dto, ApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/satislar", dto with { AliciAd = "" }, ApiFactory.Json)).StatusCode);
        Assert.Contains((await c.GetFromJsonAsync<List<SatisDto>>($"/api/satislar?baslangic={tarih:yyyy-MM-dd}", ApiFactory.Json))!, s => s.Id == satis.Id);
        Assert.Equal(once.BuAyKomisyon + 18_000, (await c.GetFromJsonAsync<KazancOzetiDto>("/api/kazanc", ApiFactory.Json))!.BuAyKomisyon);

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/satislar/{satis.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.DeleteAsync($"/api/satislar/{satis.Id}")).StatusCode);
        Assert.Equal(IlanDurumu.Aktif, (await c.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json))!.Durum);
    }

    [Fact]
    public async Task OturumYoksa_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _f.CreateClient().GetAsync("/api/kazanc")).StatusCode);
}
