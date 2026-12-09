using System.Net;
using System.Net.Http.Json;
using Emlak.Desktop.Core.Services;
using Emlak.Desktop.Core.ViewModels;
using Emlak.Shared;

namespace Emlak.Desktop.Tests;

public record GelenIstek(HttpMethod Yontem, string YolVeSorgu, string? Govde, string? Yetki, string? IcerikTuru);

/// <summary>Gerçek ağa çıkmadan istekleri kaydeden ve hazır yanıt döndüren sahte HttpMessageHandler.</summary>
public class SahteHandler : HttpMessageHandler
{
    public List<GelenIstek> Istekler { get; } = new();
    private readonly List<(HttpMethod? Yontem, string Onek, Func<GelenIstek, HttpResponseMessage> Yanit)> _yollar = new();

    public SahteHandler Yanit(HttpMethod yontem, string onek, Func<GelenIstek, HttpResponseMessage> yanit)
    { _yollar.Add((yontem, onek, yanit)); return this; }

    public SahteHandler Json(HttpMethod yontem, string onek, object? veri, HttpStatusCode kod = HttpStatusCode.OK) =>
        Yanit(yontem, onek, _ => new HttpResponseMessage(kod) { Content = JsonContent.Create(veri, options: ApiIstemci.Json) });

    public SahteHandler Problem(HttpMethod yontem, string onek, HttpStatusCode kod, string mesaj) =>
        Yanit(yontem, onek, _ => new HttpResponseMessage(kod)
        { Content = new StringContent($"{{\"title\":\"{mesaj}\",\"detail\":\"{mesaj}\",\"status\":{(int)kod}}}", System.Text.Encoding.UTF8, "application/problem+json") });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken ct)
    {
        var govde = istek.Content is null ? null : await istek.Content.ReadAsStringAsync(ct);
        var g = new GelenIstek(istek.Method, istek.RequestUri!.PathAndQuery, govde, istek.Headers.Authorization?.ToString(), istek.Content?.Headers.ContentType?.MediaType);
        Istekler.Add(g);
        foreach (var (yontem, onek, yanit) in _yollar.AsEnumerable().Reverse())
            if ((yontem is null || yontem == istek.Method) && g.YolVeSorgu.StartsWith(onek, StringComparison.Ordinal))
                return yanit(g);
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}

public class SahteUi : IKullaniciEtkilesimi
{
    public List<string> Hatalar { get; } = new();
    public List<string> Bilgiler { get; } = new();
    public bool OnayCevabi { get; set; } = true;
    public string? KaydetYolu { get; set; }
    public List<string> KaydetOnerileri { get; } = new();
    public List<string> SecilecekFotograflar { get; } = new();
    public string? Pano { get; private set; }
    public List<string> Acilanlar { get; } = new();
    public YeniIlanEslesmeViewModel? GosterilenEslesme { get; private set; }

    public void Bilgi(string mesaj) => Bilgiler.Add(mesaj);
    public void Hata(string mesaj) => Hatalar.Add(mesaj);
    public bool Onayla(string soru) => OnayCevabi;
    public string? PdfKaydetYoluSec(string onerilenAd) { KaydetOnerileri.Add(onerilenAd); return KaydetYolu; }
    public IReadOnlyList<string> FotografSec() => SecilecekFotograflar;
    public void PanoyaKopyala(string metin) => Pano = metin;
    public void DosyaAc(string yol) => Acilanlar.Add(yol);
    public void YeniIlanEslesmeleriniGoster(YeniIlanEslesmeViewModel vm) => GosterilenEslesme = vm;
}

public class SahteDosya : IDosyaServisi
{
    public Dictionary<string, byte[]> Dosyalar { get; } = new();
    public byte[] OkuBayt(string yol) => Dosyalar[yol];
    public void YazBayt(string yol, byte[] icerik) => Dosyalar[yol] = icerik;
}

public class Ortam : IDisposable
{
    public SahteHandler Handler { get; } = new();
    public SahteUi Ui { get; } = new();
    public SahteDosya Dosya { get; } = new();
    public string Klasor { get; } = Path.Combine(Path.GetTempPath(), "emlak-test-" + Guid.NewGuid().ToString("N"));
    public ApiIstemci Api { get; }
    public Baglam Baglam { get; }

    public Ortam(bool girisYapildi = true)
    {
        Api = new ApiIstemci(new HttpClient(Handler), "http://sunucu:5000");
        Baglam = new Baglam(Api, Ui, Dosya, new AyarDeposu(Path.Combine(Klasor, "ayarlar.json")));
        if (girisYapildi)
        {
            Handler.Json(HttpMethod.Post, "/api/auth/login", new TokenDto("jwt-123", DateTime.UtcNow.AddHours(8), "Test Emlakçı"));
            Api.GirisYapAsync("admin", "x").GetAwaiter().GetResult();
            Handler.Istekler.Clear();
        }
    }

    public void Dispose() { if (Directory.Exists(Klasor)) Directory.Delete(Klasor, true); }

    public static IlanDto Ilan(int id = 1, string baslik = "Deniz manzaralı daire", decimal fiyat = 2_500_000, IlanDurumu durum = IlanDurumu.Aktif) =>
        new(id, baslik, null, IlanTuru.Satilik, IlanTipi.Daire, fiyat, "İzmir", "Karşıyaka", "Bostanlı", "3+1", 4, 120, 5, 3,
            durum, null, DateTime.UtcNow, DateTime.UtcNow, "abc123", 7, new List<FotografDto>());

    public static SayfaliSonuc<IlanDto> Sayfa(params IlanDto[] ilanlar) => new(ilanlar.ToList(), ilanlar.Length, 1, 100);
}
