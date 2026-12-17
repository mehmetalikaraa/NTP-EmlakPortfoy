using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Emlak.Shared;

namespace Emlak.Api.Tests;

/// <summary>API üzerinden çok emlakçılı yetkilendirme: kayıt, İlanlarım filtresi, başkasının ilanına 403.</summary>
[Collection("api")]
public class CokluEmlakciTests
{
    private readonly ApiFactory _f;
    public CokluEmlakciTests(ApiFactory f) { _f = f; }

    private async Task<(HttpClient Istemci, TokenDto Token)> YeniEmlakciAsync()
    {
        var c = _f.CreateClient();
        var ad = "emlakci" + Guid.NewGuid().ToString("N")[..8];
        var r = await c.PostAsJsonAsync("/api/auth/kayit", new KayitDto { KullaniciAdi = ad, Sifre = "sifre123", AdSoyad = "Yeni Emlakçı", Telefon = "0532 123 45 67" }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var t = (await r.Content.ReadFromJsonAsync<TokenDto>(ApiFactory.Json))!;
        Assert.True(t.EmlakciId > 0);
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", t.Token);
        return (c, t);
    }

    [Fact]
    public async Task Kayit_AyniKullaniciAdi_400()
    {
        var c = _f.CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/kayit", new KayitDto { KullaniciAdi = "ADMIN", Sifre = "sifre123", AdSoyad = "X", Telefon = "0532" }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task BaskasininIlani_GorunurAmaDegistirilemez()
    {
        var admin = await _f.GirisliIstemciAsync();
        var ilan = await IlanTests.OlusturAsync(admin, IlanTests.Yeni("Adminin ilanı"));
        var (diger, _) = await YeniEmlakciAsync();

        var gorunen = await diger.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json);
        Assert.Equal("Emlak Danışmanı", gorunen!.EmlakciAdi);

        Assert.Equal(HttpStatusCode.Forbidden, (await diger.PutAsJsonAsync($"/api/ilanlar/{ilan.Id}", IlanTests.Yeni("Ele geçirildi"), ApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await diger.PatchAsJsonAsync($"/api/ilanlar/{ilan.Id}/durum", new DurumDegistirDto(IlanDurumu.Pasif), ApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await diger.DeleteAsync($"/api/ilanlar/{ilan.Id}")).StatusCode);
        Assert.Equal("Adminin ilanı", (await admin.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json))!.Baslik);
    }

    [Fact]
    public async Task Ilanlarim_YalnizcaKendiIlanlari_MusterilerOzel()
    {
        var (c, t) = await YeniEmlakciAsync();
        var admin = await _f.GirisliIstemciAsync();
        await IlanTests.OlusturAsync(admin, IlanTests.Yeni("Adminin"));
        var benim = await IlanTests.OlusturAsync(c, IlanTests.Yeni("Benim ilanım"));
        Assert.Equal(t.EmlakciId, benim.EmlakciId);

        var liste = await c.GetFromJsonAsync<SayfaliSonuc<IlanDto>>("/api/ilanlar?benim=true&sayfaBoyutu=100", ApiFactory.Json);
        Assert.Equal(benim.Id, Assert.Single(liste!.Ogeler).Id);

        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/musteriler", new MusteriDto { AdSoyad = "Adminin müşterisi" }, ApiFactory.Json)).StatusCode);
        var musteriler = await c.GetFromJsonAsync<List<MusteriDto>>("/api/musteriler", ApiFactory.Json);
        Assert.Empty(musteriler!);
    }
}
