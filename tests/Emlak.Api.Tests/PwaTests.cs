using System.Net;

namespace Emlak.Api.Tests;

/// <summary>/m/ altındaki telefon paneli (PWA) statik dosyaları oturumsuz servis edilmeli.</summary>
[Collection("api")]
public class PwaTests
{
    private readonly ApiFactory _f;
    public PwaTests(ApiFactory f) { _f = f; }

    [Theory]
    [InlineData("/m/", "text/html")]
    [InlineData("/m/index.html", "text/html")]
    [InlineData("/m/app.js", "text/javascript")]
    [InlineData("/m/style.css", "text/css")]
    [InlineData("/m/manifest.webmanifest", "application/manifest+json")]
    [InlineData("/m/service-worker.js", "text/javascript")]
    [InlineData("/m/ikon/icon.svg", "image/svg+xml")]
    [InlineData("/m/ikon/icon-192.png", "image/png")]
    [InlineData("/m/ikon/icon-512.png", "image/png")]
    public async Task Pwa_dosyalari_oturumsuz_dogru_tipte_servis_edilir(string yol, string tip)
    {
        var r = await _f.CreateClient().GetAsync(yol);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(tip, r.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Index_manifesti_baglar_ve_manifest_gecerli_json_dir()
    {
        var c = _f.CreateClient();
        Assert.Contains("manifest.webmanifest", await c.GetStringAsync("/m/"));
        using var doc = System.Text.Json.JsonDocument.Parse(await c.GetStringAsync("/m/manifest.webmanifest"));
        Assert.Equal("/m/", doc.RootElement.GetProperty("start_url").GetString());
        Assert.Equal("standalone", doc.RootElement.GetProperty("display").GetString());
        Assert.True(doc.RootElement.GetProperty("icons").GetArrayLength() >= 2);
    }

    [Fact]
    public async Task Service_worker_api_istegini_onbellege_almaz()
    {
        var sw = await _f.CreateClient().GetStringAsync("/m/service-worker.js");
        var kabukListesi = sw[sw.IndexOf("const KABUK", StringComparison.Ordinal)..sw.IndexOf("self.addEventListener('install'", StringComparison.Ordinal)];
        Assert.DoesNotContain("/api", kabukListesi.Split('\n')[0]);
        Assert.Contains("if (!kabukta) return;", sw);
    }

    [Fact]
    public async Task M_yolu_sona_egik_cizgiye_yonlenir_ve_api_hala_korumali()
    {
        var c = _f.CreateClient(new() { AllowAutoRedirect = false });
        var r = await c.GetAsync("/m");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/m/", r.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/ilanlar")).StatusCode);
    }
}
