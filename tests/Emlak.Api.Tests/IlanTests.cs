using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Emlak.Shared;

namespace Emlak.Api.Tests;

[Collection("api")]
public class IlanTests
{
    private readonly ApiFactory _f;
    public IlanTests(ApiFactory f) { _f = f; }

    internal static IlanKaydetDto Yeni(string baslik = "Test İlanı", decimal fiyat = 2_000_000) => new()
    {
        Baslik = baslik, Tur = IlanTuru.Satilik, Tip = IlanTipi.Daire, Fiyat = fiyat, Il = "İzmir", Ilce = "Karşıyaka",
        OdaSayisi = "3+1", M2 = 120, Aciklama = "Açıklama"
    };

    internal static async Task<IlanDto> OlusturAsync(HttpClient c, IlanKaydetDto d)
    {
        var r = await c.PostAsJsonAsync("/api/ilanlar", d, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<IlanDto>(ApiFactory.Json))!;
    }

    [Fact]
    public async Task Ilan_olustur_oku_guncelle_durum_degistir_sil()
    {
        var c = await _f.GirisliIstemciAsync();

        var olusan = await OlusturAsync(c, Yeni("CRUD İlanı"));
        Assert.True(olusan.Id > 0);
        Assert.Equal(IlanDurumu.Aktif, olusan.Durum);
        Assert.Equal(4, olusan.Oda);                       // "3+1" -> toplam 4
        Assert.Matches("^[a-z0-9]{8}$", olusan.HerkeseAcikKod);

        var oku = await c.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{olusan.Id}", ApiFactory.Json);
        Assert.Equal("CRUD İlanı", oku!.Baslik);

        var put = await c.PutAsJsonAsync($"/api/ilanlar/{olusan.Id}", Yeni("Güncel Başlık", 2_500_000), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var guncel = (await put.Content.ReadFromJsonAsync<IlanDto>(ApiFactory.Json))!;
        Assert.Equal("Güncel Başlık", guncel.Baslik);
        Assert.Equal(2_500_000m, guncel.Fiyat);
        Assert.Equal(olusan.HerkeseAcikKod, guncel.HerkeseAcikKod);   // kod değişmez
        Assert.True(guncel.GuncellemeTarihi >= olusan.GuncellemeTarihi);

        var patch = await c.PatchAsJsonAsync($"/api/ilanlar/{olusan.Id}/durum", new DurumDegistirDto(IlanDurumu.Satildi), ApiFactory.Json);
        Assert.Equal(IlanDurumu.Satildi, (await patch.Content.ReadFromJsonAsync<IlanDto>(ApiFactory.Json))!.Durum);

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/ilanlar/{olusan.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/ilanlar/{olusan.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.DeleteAsync($"/api/ilanlar/{olusan.Id}")).StatusCode);
    }

    [Fact]
    public async Task Eski_surumle_guncelleme_409()
    {
        var c = await _f.GirisliIstemciAsync();
        var ilan = await OlusturAsync(c, Yeni("Sürüm"));
        var ilk = await c.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json);
        Task<HttpResponseMessage> Kaydet(string baslik) =>
            c.PutAsJsonAsync($"/api/ilanlar/{ilan.Id}", Yeni(baslik) with { BilinenGuncelleme = ilk!.GuncellemeTarihi }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, (await Kaydet("Birinci")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Kaydet("İkinci")).StatusCode);
        Assert.Equal("Birinci", (await c.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json))!.Baslik);
    }

    [Fact]
    public async Task Gecersiz_ilan_400_ve_turkce_hata_mesaji()
    {
        var c = await _f.GirisliIstemciAsync();
        var r = await c.PostAsJsonAsync("/api/ilanlar", Yeni("") with { Fiyat = 0, OdaSayisi = "abc" }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var govde = await r.Content.ReadAsStringAsync();
        Assert.Contains("Başlık gerekli", govde);
        Assert.Contains("Fiyat", govde);
        Assert.Contains("Oda sayısı", govde);
    }

    [Fact]
    public async Task Olmayan_ev_sahibi_400()
    {
        var c = await _f.GirisliIstemciAsync();
        var r = await c.PostAsJsonAsync("/api/ilanlar", Yeni() with { EvSahibiId = 99999 }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Liste_filtreler_ve_sayfalama_calisir()
    {
        var c = await _f.GirisliIstemciAsync();
        var oz = Guid.NewGuid().ToString("N")[..8];
        for (int i = 0; i < 3; i++) await OlusturAsync(c, Yeni($"Filtre-{oz}-{i}", 1_000_000 + i * 100_000));
        await OlusturAsync(c, Yeni($"Filtre-{oz}-kira") with { Tur = IlanTuru.Kiralik, Fiyat = 15_000 });

        var hepsi = await c.GetFromJsonAsync<SayfaliSonuc<IlanDto>>($"/api/ilanlar?q=Filtre-{oz}", ApiFactory.Json);
        Assert.Equal(4, hepsi!.Toplam);
        var kira = await c.GetFromJsonAsync<SayfaliSonuc<IlanDto>>($"/api/ilanlar?q=Filtre-{oz}&tur=kiralik", ApiFactory.Json);
        Assert.Single(kira!.Ogeler);
        var fiyat = await c.GetFromJsonAsync<SayfaliSonuc<IlanDto>>($"/api/ilanlar?q=Filtre-{oz}&tur=satilik&minFiyat=1100000", ApiFactory.Json);
        Assert.Equal(2, fiyat!.Toplam);
        var sayfa = await c.GetFromJsonAsync<SayfaliSonuc<IlanDto>>($"/api/ilanlar?q=Filtre-{oz}&sayfa=2&sayfaBoyutu=3", ApiFactory.Json);
        Assert.Single(sayfa!.Ogeler);
        Assert.Equal(4, sayfa.Toplam);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.GetAsync("/api/ilanlar?tur=bilinmeyen")).StatusCode);
    }

    [Fact]
    public async Task Fotograf_yukle_servis_et_ve_sil_gecersiz_dosyayi_reddet()
    {
        var c = await _f.GirisliIstemciAsync();
        var ilan = await OlusturAsync(c, Yeni("Fotoğraflı"));
        // Minimal geçerli PNG imzası + dolgu
        byte[] png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 1, 2, 3 };
        using var form = new MultipartFormDataContent();
        var ic = new ByteArrayContent(png); ic.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(ic, "dosya", "x.png");
        var r = await c.PostAsync($"/api/ilanlar/{ilan.Id}/fotograf", form);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var foto = (await r.Content.ReadFromJsonAsync<FotografDto>(ApiFactory.Json))!;
        Assert.StartsWith("/foto/", foto.Url);

        Assert.Equal(HttpStatusCode.OK, (await _f.CreateClient().GetAsync(foto.Url)).StatusCode);      // herkese açık servis
        Assert.Single((await c.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json))!.Fotograflar);

        using var kotu = new MultipartFormDataContent { { new ByteArrayContent("merhaba dünya!!"u8.ToArray()), "dosya", "x.png" } };
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsync($"/api/ilanlar/{ilan.Id}/fotograf", kotu)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await c.DeleteAsync($"/api/ilanlar/{ilan.Id}/fotograf/{foto.Id}")).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await _f.CreateClient().GetAsync(foto.Url)).StatusCode);   // dosya silindi
    }

    [Fact]
    public async Task Herkese_acik_sayfa_goruntulenmeyi_30_dk_icinde_tekrar_saymaz_ve_pasif_ilan_404()
    {
        var c = await _f.GirisliIstemciAsync();
        var ilan = await OlusturAsync(c, Yeni("<b>Sayfa</b> İlanı"));

        // Çerez tutan anonim ziyaretçi
        var z1 = _f.CreateClient(new() { HandleCookies = true });
        var s1 = await z1.GetAsync($"/i/{ilan.HerkeseAcikKod}");
        Assert.Equal(HttpStatusCode.OK, s1.StatusCode);
        var html = await s1.Content.ReadAsStringAsync();
        Assert.Contains("Sayfa", html);
        Assert.DoesNotContain("<b>Sayfa</b>", html);          // HTML kaçışlanıyor
        Assert.Contains("İzmir", html);                       // Türkçe karakterler kaçışlanmadan geliyor
        await z1.GetAsync($"/i/{ilan.HerkeseAcikKod}");
        await z1.GetAsync($"/i/{ilan.HerkeseAcikKod}");
        Assert.Equal(1, (await c.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json))!.GoruntulenmeSayisi);

        await _f.CreateClient(new() { HandleCookies = true }).GetAsync($"/i/{ilan.HerkeseAcikKod}");   // başka ziyaretçi
        Assert.Equal(2, (await c.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json))!.GoruntulenmeSayisi);

        Assert.Equal(HttpStatusCode.NotFound, (await z1.GetAsync("/i/yokyokyo")).StatusCode);
        await c.PatchAsJsonAsync($"/api/ilanlar/{ilan.Id}/durum", new DurumDegistirDto(IlanDurumu.Pasif), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.NotFound, (await z1.GetAsync($"/i/{ilan.HerkeseAcikKod}")).StatusCode);
    }

    [Fact]
    public async Task Favori_ayni_ziyaretci_icin_toggle()
    {
        var c = await _f.GirisliIstemciAsync();
        var ilan = await OlusturAsync(c, Yeni("Favori"));
        var z = _f.CreateClient(new() { HandleCookies = true });
        await z.GetAsync($"/i/{ilan.HerkeseAcikKod}");   // çerezi alır
        var a = await z.PostAsync($"/i/{ilan.HerkeseAcikKod}/favori", null);
        Assert.Contains("\"favori\":true", await a.Content.ReadAsStringAsync());
        var b = await z.PostAsync($"/i/{ilan.HerkeseAcikKod}/favori", null);
        Assert.Contains("\"favori\":false", await b.Content.ReadAsStringAsync());
    }
}
