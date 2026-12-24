using System.Net;
using System.Net.Http.Json;
using System.Text;
using Emlak.Shared;

namespace Emlak.Api.Tests;

[Collection("api")]
public class MusteriPortfoyTests
{
    private readonly ApiFactory _f;
    public MusteriPortfoyTests(ApiFactory f) { _f = f; }

    [Fact]
    public async Task Ters_fiyat_araligi_400()
    {
        var c = await _f.GirisliIstemciAsync();
        var r = await c.PostAsJsonAsync("/api/musteriler", new MusteriDto { AdSoyad = "Ters", MinFiyat = 5, MaxFiyat = 1 }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("En düşük fiyat", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Musteri_crud_eslesen_ilanlar_ve_portfoy_pdf()
    {
        var c = await _f.GirisliIstemciAsync();
        var uygun = await IlanTests.OlusturAsync(c, IlanTests.Yeni("Uygun daire") with { Fiyat = 3_000_000, Il = "Bursa", Ilce = "Nilüfer", OdaSayisi = "3+1", M2 = 130 });
        var uyumsuz = await IlanTests.OlusturAsync(c, IlanTests.Yeni("Kiralık uyumsuz") with { Tur = IlanTuru.Kiralik, Fiyat = 20_000, Il = "Bursa", Ilce = "Nilüfer" });

        var mr = await c.PostAsJsonAsync("/api/musteriler", new MusteriDto
        { AdSoyad = "Şule Çağlar", Telefon = "05551112233", ArananTur = IlanTuru.Satilik, MaxFiyat = 3_200_000, ArananIl = "Bursa", MinOda = 4, MaxOda = 4 }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, mr.StatusCode);
        var musteri = (await mr.Content.ReadFromJsonAsync<MusteriDto>(ApiFactory.Json))!;

        var eslesen = (await c.GetFromJsonAsync<List<EslesenIlanDto>>($"/api/musteriler/{musteri.Id}/eslesen-ilanlar", ApiFactory.Json))!;
        Assert.Contains(eslesen, e => e.Ilan.Id == uygun.Id && e.Uyum == 100);
        Assert.DoesNotContain(eslesen, e => e.Ilan.Id == uyumsuz.Id);
        Assert.Equal(eslesen.OrderByDescending(e => e.Uyum).Select(e => e.Ilan.Id), eslesen.Select(e => e.Ilan.Id));

        var ters = (await c.GetFromJsonAsync<List<EslesenMusteriDto>>($"/api/ilanlar/{uygun.Id}/eslesen-musteriler", ApiFactory.Json))!;
        Assert.Contains(ters, t => t.Musteri.Id == musteri.Id && t.Uyum == 100);

        var pdf = await c.PostAsJsonAsync("/api/portfoyler", new PortfoyOlusturDto { MusteriId = musteri.Id, IlanIdleri = { uygun.Id, uyumsuz.Id } }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        var bytes = await pdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        Assert.True(bytes.Length > 2000);
        Assert.Contains("%%EOF", Encoding.ASCII.GetString(bytes[^32..]));

        var gecmis = (await c.GetFromJsonAsync<List<PortfoyGecmisDto>>("/api/portfoyler", ApiFactory.Json))!;
        Assert.Contains(gecmis, g => g.MusteriId == musteri.Id && g.IlanIdleri.Count == 2 && g.PdfAdi.EndsWith(".pdf"));

        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/portfoyler", new PortfoyOlusturDto { MusteriId = musteri.Id, IlanIdleri = { 987654 } }, ApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsJsonAsync("/api/portfoyler", new PortfoyOlusturDto { MusteriId = 987654, IlanIdleri = { uygun.Id } }, ApiFactory.Json)).StatusCode);

        var put = await c.PutAsJsonAsync($"/api/musteriler/{musteri.Id}", musteri with { AdSoyad = "Şule Güncel" }, ApiFactory.Json);
        Assert.Equal("Şule Güncel", (await put.Content.ReadFromJsonAsync<MusteriDto>(ApiFactory.Json))!.AdSoyad);
        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/musteriler/{musteri.Id}")).StatusCode);
    }

    [Fact]
    public async Task Musait_saatler_guncellenir_ve_panel_doner()
    {
        var c = await _f.GirisliIstemciAsync();
        var varsayilan = (await c.GetFromJsonAsync<List<MusaitSaatDto>>("/api/musait-saatler", ApiFactory.Json))!;
        Assert.Equal(6, varsayilan.Count);   // Pzt-Cmt tohumu
        var kotu = new List<MusaitSaatDto> { new(1, new(9, 0), new(12, 0)), new(1, new(11, 0), new(13, 0)) };
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PutAsJsonAsync("/api/musait-saatler", kotu, ApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.PutAsJsonAsync("/api/musait-saatler", varsayilan, ApiFactory.Json)).StatusCode);

        var panel = (await c.GetFromJsonAsync<PanelDto>("/api/panel", ApiFactory.Json))!;
        Assert.Equal(14, panel.SonOnDortGun.Count);
        Assert.True(panel.AktifIlanSayisi >= 0);
    }
}
