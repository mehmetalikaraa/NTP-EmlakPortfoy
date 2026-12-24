using System.Net;
using System.Net.Http.Json;
using Emlak.Shared;

namespace Emlak.Api.Tests;

[Collection("api")]
public class FiyatGecmisiTests
{
    private readonly ApiFactory _f;
    public FiyatGecmisiTests(ApiFactory f) { _f = f; }

    [Fact]
    public async Task Dusen_fiyat_sitede_etiketlenir_gecmis_yalnizca_sahibine_acilir()
    {
        var c = await _f.GirisliIstemciAsync();
        var il = "FiyatIl" + Guid.NewGuid().ToString("N")[..8];
        var dto = new IlanKaydetDto { Baslik = "Fiyatı Düşen", Tip = IlanTipi.Daire, Fiyat = 5_000_000, Il = il, Ilce = "Merkez" };
        var ilan = await IlanTests.OlusturAsync(c, dto);
        await IlanTests.OlusturAsync(c, dto with { Baslik = "Sabit Fiyatlı" });
        var site = _f.CreateClient();
        Assert.DoesNotContain("fiyat-dustu", await site.GetStringAsync("/?il=" + il));

        (await c.PutAsJsonAsync($"/api/ilanlar/{ilan.Id}", dto with { Fiyat = 4_500_000 }, ApiFactory.Json)).EnsureSuccessStatusCode();

        var liste = await site.GetStringAsync("/?il=" + il);
        Assert.Equal(2, liste.Split("Fiyat düştü %10 <del>5.000.000 ₺</del>").Length); // yalnızca bir kartta
        Assert.Contains("Fiyat düştü %10 <del>5.000.000 ₺</del>", await site.GetStringAsync("/i/" + ilan.HerkeseAcikKod));
        Assert.Contains("\"dususYuzde\":10", await site.GetStringAsync("/favorilerim/liste?kodlar=" + ilan.HerkeseAcikKod));

        var gecmis = await c.GetFromJsonAsync<List<FiyatDegisimiDto>>($"/api/ilanlar/{ilan.Id}/fiyat-gecmisi", ApiFactory.Json);
        Assert.Equal((5_000_000m, 4_500_000m), (Assert.Single(gecmis!).EskiFiyat, gecmis![0].YeniFiyat));
        Assert.Equal(HttpStatusCode.Unauthorized, (await site.GetAsync($"/api/ilanlar/{ilan.Id}/fiyat-gecmisi")).StatusCode);

        var kayit = await site.PostAsJsonAsync("/api/auth/kayit", new KayitDto { KullaniciAdi = "f" + Guid.NewGuid().ToString("N")[..8], Sifre = "sifre123", AdSoyad = "Diğer", Telefon = "0532 000 00 01" }, ApiFactory.Json);
        var token = (await kayit.Content.ReadFromJsonAsync<TokenDto>(ApiFactory.Json))!.Token;
        site.DefaultRequestHeaders.Authorization = new("Bearer", token);
        Assert.Equal(HttpStatusCode.Forbidden, (await site.GetAsync($"/api/ilanlar/{ilan.Id}/fiyat-gecmisi")).StatusCode);
    }
}
