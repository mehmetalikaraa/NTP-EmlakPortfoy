using System.Net;
using Emlak.Desktop.Core.Services;
using Emlak.Shared;

namespace Emlak.Desktop.Tests;

public class ApiIstemciTestleri
{
    [Fact]
    public async Task Giris_tokeni_saklar_ve_sonraki_isteklere_Bearer_ekler()
    {
        using var o = new Ortam(girisYapildi: false);
        o.Handler.Json(HttpMethod.Post, "/api/auth/login", new TokenDto("jwt-abc", DateTime.UtcNow.AddHours(1), "Ayşe Emlak"));
        o.Handler.Json(HttpMethod.Get, "/api/musteriler", new List<MusteriDto>());

        var t = await o.Api.GirisYapAsync("admin", "gizli");
        await o.Api.MusterilerAsync();

        Assert.Equal("Ayşe Emlak", o.Api.AdSoyad);
        Assert.True(o.Api.GirisYapildi);
        Assert.Null(o.Handler.Istekler[0].Yetki);
        Assert.Contains("\"kullaniciAdi\":\"admin\"", o.Handler.Istekler[0].Govde);
        Assert.Equal("Bearer jwt-abc", o.Handler.Istekler[1].Yetki);
        Assert.Equal("jwt-abc", t.Token);
    }

    [Fact]
    public async Task Hata_yanitindaki_Turkce_mesaj_ApiHatasi_olarak_gelir()
    {
        using var o = new Ortam(false);
        o.Handler.Problem(HttpMethod.Post, "/api/auth/login", HttpStatusCode.Unauthorized, "Kullanıcı adı veya şifre hatalı.");
        var e = await Assert.ThrowsAsync<ApiHatasi>(() => o.Api.GirisYapAsync("a", "b"));
        Assert.Equal("Kullanıcı adı veya şifre hatalı.", e.Message);
        Assert.Equal(HttpStatusCode.Unauthorized, e.Durum);
    }

    [Fact]
    public async Task Dogrulama_hatalari_satir_satir_birlestirilir()
    {
        using var o = new Ortam();
        o.Handler.Yanit(HttpMethod.Post, "/api/ilanlar", _ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        { Content = new StringContent("{\"title\":\"One or more validation errors occurred.\",\"errors\":{\"Baslik\":[\"Başlık gerekli.\"],\"Il\":[\"İl gerekli.\"]}}") });
        var e = await Assert.ThrowsAsync<ApiHatasi>(() => o.Api.IlanEkleAsync(new IlanKaydetDto()));
        Assert.Contains("Başlık gerekli.", e.Message);
        Assert.Contains("İl gerekli.", e.Message);
    }

    [Fact]
    public async Task Baglanti_hatasi_anlasilir_mesaja_cevrilir()
    {
        var http = new HttpClient(new HataFirlatanHandler());
        var api = new ApiIstemci(http, "http://yok:1");
        var e = await Assert.ThrowsAsync<ApiHatasi>(() => api.MusterilerAsync());
        Assert.Contains("Sunucuya bağlanılamadı", e.Message);
    }

    [Fact]
    public async Task Ilan_listesi_filtreleri_sorguya_yazar_ve_sayfalari_birlestirir()
    {
        using var o = new Ortam();
        int cagri = 0;
        o.Handler.Yanit(HttpMethod.Get, "/api/ilanlar?", _ =>
        {
            cagri++;
            var ilanlar = cagri == 1 ? new List<IlanDto> { Ortam.Ilan(1), Ortam.Ilan(2) } : new List<IlanDto> { Ortam.Ilan(3) };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = System.Net.Http.Json.JsonContent.Create(new SayfaliSonuc<IlanDto>(ilanlar, 3, cagri, 2), options: ApiIstemci.Json) };
        });
        var liste = await o.Api.IlanlarAsync(new IlanFiltre(Durum: "aktif", Il: "İzmir", MinFiyat: 1500000.5m, Arama: "deniz & göl"));
        Assert.Equal(3, liste.Count);
        var yol = o.Handler.Istekler[0].YolVeSorgu;
        Assert.Contains("durum=aktif", yol);
        Assert.Contains("il=%C4%B0zmir", yol);
        Assert.Contains("minFiyat=1500000.5", yol);
        Assert.Contains("q=deniz%20%26%20g%C3%B6l", yol);
        Assert.Contains("sayfa=1", yol);
        Assert.Contains("sayfa=2", o.Handler.Istekler[1].YolVeSorgu);
    }

    [Fact]
    public async Task Portfoy_pdf_baytlari_ve_dosya_adi_doner()
    {
        using var o = new Ortam();
        o.Handler.Yanit(HttpMethod.Post, "/api/portfoyler", _ =>
        {
            var y = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 0x25, 0x50, 0x44, 0x46 }) };
            y.Content.Headers.ContentType = new("application/pdf");
            y.Content.Headers.ContentDisposition = new("attachment") { FileName = "portfoy-m1.pdf" };
            return y;
        });
        var pdf = await o.Api.PortfoyOlusturAsync(1, new[] { 4, 5 });
        Assert.Equal(new byte[] { 0x25, 0x50, 0x44, 0x46 }, pdf.Icerik);
        Assert.Equal("portfoy-m1.pdf", pdf.DosyaAdi);
        Assert.Contains("\"ilanIdleri\":[4,5]", o.Handler.Istekler[0].Govde);
    }

    [Fact]
    public void Ilan_linki_ve_foto_url_adrese_gore_olusur()
    {
        using var o = new Ortam();
        Assert.Equal("http://sunucu:5000/i/abc123", o.Api.IlanLinki("abc123"));
        Assert.Equal("http://sunucu:5000/foto/1/x.jpg", o.Api.FotoUrl("/foto/1/x.jpg"));
        o.Api.AdresAyarla("emlak.example.com:8080/");
        Assert.Equal("http://emlak.example.com:8080", o.Api.Adres);
    }

    private class HataFirlatanHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) => throw new HttpRequestException("refused");
    }
}
