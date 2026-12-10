using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Emlak.Shared;

namespace Emlak.Desktop.Core.Services;

/// <summary>API'nin döndürdüğü hata; Mesaj kullanıcıya gösterilebilir Türkçe metindir.</summary>
public class ApiHatasi : Exception
{
    public HttpStatusCode? Durum { get; }
    public ApiHatasi(string mesaj, HttpStatusCode? durum = null, Exception? ic = null) : base(mesaj, ic) { Durum = durum; }
}

public record IlanFiltre(string? Durum = null, string? Tur = null, string? Tip = null, string? Il = null, string? Ilce = null,
    decimal? MinFiyat = null, decimal? MaxFiyat = null, string? Arama = null);

public record PdfSonuc(byte[] Icerik, string DosyaAdi);

public interface IApiIstemci
{
    string Adres { get; }
    bool GirisYapildi { get; }
    string? AdSoyad { get; }
    void AdresAyarla(string adres);
    void CikisYap();
    string IlanLinki(string herkeseAcikKod);
    string FotoUrl(string goreliUrl);

    Task<TokenDto> GirisYapAsync(string kullaniciAdi, string sifre, CancellationToken ct = default);
    Task<PanelDto> PanelAsync(CancellationToken ct = default);

    Task<List<IlanDto>> IlanlarAsync(IlanFiltre? filtre = null, CancellationToken ct = default);
    Task<IlanDto> IlanGetirAsync(int id, CancellationToken ct = default);
    Task<IlanDto> IlanEkleAsync(IlanKaydetDto d, CancellationToken ct = default);
    Task<IlanDto> IlanGuncelleAsync(int id, IlanKaydetDto d, CancellationToken ct = default);
    Task IlanSilAsync(int id, CancellationToken ct = default);
    Task<IlanDto> IlanDurumDegistirAsync(int id, IlanDurumu durum, CancellationToken ct = default);
    Task<FotografDto> FotografYukleAsync(int ilanId, string dosyaAdi, byte[] icerik, CancellationToken ct = default);
    Task FotografSilAsync(int ilanId, int fotoId, CancellationToken ct = default);
    Task<List<EslesenMusteriDto>> EslesenMusterilerAsync(int ilanId, CancellationToken ct = default);

    Task<List<MusteriDto>> MusterilerAsync(string? arama = null, CancellationToken ct = default);
    Task<MusteriDto> MusteriEkleAsync(MusteriDto d, CancellationToken ct = default);
    Task<MusteriDto> MusteriGuncelleAsync(int id, MusteriDto d, CancellationToken ct = default);
    Task MusteriSilAsync(int id, CancellationToken ct = default);
    Task<List<EslesenIlanDto>> EslesenIlanlarAsync(int musteriId, CancellationToken ct = default);
    Task<PdfSonuc> PortfoyOlusturAsync(int musteriId, IEnumerable<int> ilanIdleri, CancellationToken ct = default);

    Task<List<EvSahibiDto>> EvSahipleriAsync(CancellationToken ct = default);
    Task<EvSahibiDto> EvSahibiEkleAsync(EvSahibiDto d, CancellationToken ct = default);
    Task<EvSahibiDto> EvSahibiGuncelleAsync(int id, EvSahibiDto d, CancellationToken ct = default);
    Task EvSahibiSilAsync(int id, CancellationToken ct = default);

    Task<List<RandevuDto>> RandevularAsync(RandevuDurumu? durum = null, DateOnly? tarih = null, CancellationToken ct = default);
    Task<RandevuDto> RandevuOnaylaAsync(int id, CancellationToken ct = default);
    Task<RandevuDto> RandevuReddetAsync(int id, CancellationToken ct = default);
    Task<RandevuDto> RandevuEkleAsync(RandevuEkleDto d, CancellationToken ct = default);

    Task<List<MusaitSaatDto>> MusaitSaatlerAsync(CancellationToken ct = default);
    Task<List<MusaitSaatDto>> MusaitSaatleriKaydetAsync(List<MusaitSaatDto> liste, CancellationToken ct = default);
}

public class ApiIstemci : IApiIstemci
{
    public static readonly JsonSerializerOptions Json = Olustur();

    private static JsonSerializerOptions Olustur()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        o.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return o;
    }

    private readonly HttpClient _http;
    private string? _token;

    public ApiIstemci(HttpClient http, string adres = AyarDeposu.VarsayilanAdres)
    {
        _http = http;
        Adres = AyarDeposu.AdresDuzelt(adres) ?? AyarDeposu.VarsayilanAdres;
    }

    public string Adres { get; private set; }
    public bool GirisYapildi => !string.IsNullOrEmpty(_token);
    public string? AdSoyad { get; private set; }

    public void AdresAyarla(string adres)
    {
        Adres = AyarDeposu.AdresDuzelt(adres) ?? throw new ApiHatasi("API adresi geçersiz. Örnek: http://localhost:5080");
    }

    public void CikisYap() { _token = null; AdSoyad = null; }
    public string IlanLinki(string kod) => $"{Adres}/i/{kod}";
    public string FotoUrl(string goreli) => goreli.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? goreli : Adres + (goreli.StartsWith('/') ? goreli : "/" + goreli);

    // ---- temel istek yardımcıları ----

    private async Task<HttpResponseMessage> GonderAsync(HttpMethod yontem, string yol, HttpContent? icerik, CancellationToken ct)
    {
        using var istek = new HttpRequestMessage(yontem, Adres + yol) { Content = icerik };
        if (_token is not null) istek.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        HttpResponseMessage yanit;
        try { yanit = await _http.SendAsync(istek, ct); }
        catch (HttpRequestException e) { throw new ApiHatasi($"Sunucuya bağlanılamadı ({Adres}). Adresi ve sunucunun çalıştığını kontrol edin.", null, e); }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested) { throw new ApiHatasi("Sunucu zamanında yanıt vermedi.", null, e); }
        if (yanit.IsSuccessStatusCode) return yanit;
        using (yanit) throw await HataOlusturAsync(yanit);
    }

    internal static async Task<ApiHatasi> HataOlusturAsync(HttpResponseMessage yanit)
    {
        string? mesaj = null;
        try
        {
            var metin = await yanit.Content.ReadAsStringAsync();
            if (!string.IsNullOrWhiteSpace(metin))
            {
                using var doc = JsonDocument.Parse(metin);
                var kok = doc.RootElement;
                if (kok.ValueKind == JsonValueKind.Object)
                {
                    if (kok.TryGetProperty("errors", out var hatalar) && hatalar.ValueKind == JsonValueKind.Object)
                    {
                        var satirlar = hatalar.EnumerateObject()
                            .SelectMany(p => p.Value.ValueKind == JsonValueKind.Array ? p.Value.EnumerateArray().Select(x => x.GetString()) : new[] { p.Value.GetString() })
                            .Where(s => !string.IsNullOrWhiteSpace(s));
                        mesaj = string.Join(Environment.NewLine, satirlar);
                    }
                    if (string.IsNullOrWhiteSpace(mesaj) && kok.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String) mesaj = d.GetString();
                    if (string.IsNullOrWhiteSpace(mesaj) && kok.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String) mesaj = t.GetString();
                }
            }
        }
        catch (JsonException) { }
        if (string.IsNullOrWhiteSpace(mesaj))
            mesaj = yanit.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Oturum geçersiz veya süresi dolmuş. Lütfen yeniden giriş yapın.",
                HttpStatusCode.NotFound => "Kayıt bulunamadı.",
                HttpStatusCode.TooManyRequests => "Çok fazla istek gönderildi. Biraz bekleyip tekrar deneyin.",
                _ => $"Sunucu hatası ({(int)yanit.StatusCode})."
            };
        return new ApiHatasi(mesaj!, yanit.StatusCode);
    }

    private async Task<T> OkuAsync<T>(HttpMethod yontem, string yol, object? govde, CancellationToken ct)
    {
        using var yanit = await GonderAsync(yontem, yol, govde is null ? null : JsonContent.Create(govde, govde.GetType(), options: Json), ct);
        try { return (await yanit.Content.ReadFromJsonAsync<T>(Json, ct))!; }
        catch (JsonException e) { throw new ApiHatasi("Sunucudan beklenmeyen bir yanıt alındı.", yanit.StatusCode, e); }
    }

    private async Task GonderSadeceAsync(HttpMethod yontem, string yol, CancellationToken ct)
    {
        using var yanit = await GonderAsync(yontem, yol, null, ct);
    }

    private static string Sorgu(params (string Ad, string? Deger)[] ciftler)
    {
        var parcalar = ciftler.Where(c => !string.IsNullOrWhiteSpace(c.Deger)).Select(c => $"{c.Ad}={Uri.EscapeDataString(c.Deger!)}").ToList();
        return parcalar.Count == 0 ? "" : "?" + string.Join("&", parcalar);
    }

    private static string Ad(Enum e) { var s = e.ToString(); return char.ToLowerInvariant(s[0]) + s[1..]; }
    private static string Sayi(decimal? d) => d?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";

    // ---- uçlar ----

    public async Task<TokenDto> GirisYapAsync(string kullaniciAdi, string sifre, CancellationToken ct = default)
    {
        var t = await OkuAsync<TokenDto>(HttpMethod.Post, "/api/auth/login", new GirisDto(kullaniciAdi, sifre), ct);
        _token = t.Token; AdSoyad = t.AdSoyad;
        return t;
    }

    public Task<PanelDto> PanelAsync(CancellationToken ct = default) => OkuAsync<PanelDto>(HttpMethod.Get, "/api/panel", null, ct);

    public async Task<List<IlanDto>> IlanlarAsync(IlanFiltre? f = null, CancellationToken ct = default)
    {
        f ??= new IlanFiltre();
        var hepsi = new List<IlanDto>();
        for (int sayfa = 1; sayfa <= 50; sayfa++)
        {
            var sorgu = Sorgu(("durum", f.Durum), ("tur", f.Tur), ("tip", f.Tip), ("il", f.Il), ("ilce", f.Ilce),
                ("minFiyat", Sayi(f.MinFiyat)), ("maxFiyat", Sayi(f.MaxFiyat)), ("q", f.Arama),
                ("sayfa", sayfa.ToString()), ("sayfaBoyutu", "100"));
            var s = await OkuAsync<SayfaliSonuc<IlanDto>>(HttpMethod.Get, "/api/ilanlar" + sorgu, null, ct);
            hepsi.AddRange(s.Ogeler);
            if (hepsi.Count >= s.Toplam || s.Ogeler.Count == 0) break;
        }
        return hepsi;
    }

    public Task<IlanDto> IlanGetirAsync(int id, CancellationToken ct = default) => OkuAsync<IlanDto>(HttpMethod.Get, $"/api/ilanlar/{id}", null, ct);
    public Task<IlanDto> IlanEkleAsync(IlanKaydetDto d, CancellationToken ct = default) => OkuAsync<IlanDto>(HttpMethod.Post, "/api/ilanlar", d, ct);
    public Task<IlanDto> IlanGuncelleAsync(int id, IlanKaydetDto d, CancellationToken ct = default) => OkuAsync<IlanDto>(HttpMethod.Put, $"/api/ilanlar/{id}", d, ct);
    public Task IlanSilAsync(int id, CancellationToken ct = default) => GonderSadeceAsync(HttpMethod.Delete, $"/api/ilanlar/{id}", ct);
    public Task<IlanDto> IlanDurumDegistirAsync(int id, IlanDurumu durum, CancellationToken ct = default) =>
        OkuAsync<IlanDto>(HttpMethod.Patch, $"/api/ilanlar/{id}/durum", new DurumDegistirDto(durum), ct);

    public async Task<FotografDto> FotografYukleAsync(int ilanId, string dosyaAdi, byte[] icerik, CancellationToken ct = default)
    {
        var parca = new ByteArrayContent(icerik);
        var uzanti = Path.GetExtension(dosyaAdi).ToLowerInvariant();
        parca.Headers.ContentType = new MediaTypeHeaderValue(uzanti switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" });
        var form = new MultipartFormDataContent { { parca, "dosya", dosyaAdi.Split('\\', '/').Last() } };
        using var yanit = await GonderAsync(HttpMethod.Post, $"/api/ilanlar/{ilanId}/fotograf", form, ct);
        return (await yanit.Content.ReadFromJsonAsync<FotografDto>(Json, ct))!;
    }

    public Task FotografSilAsync(int ilanId, int fotoId, CancellationToken ct = default) => GonderSadeceAsync(HttpMethod.Delete, $"/api/ilanlar/{ilanId}/fotograf/{fotoId}", ct);
    public Task<List<EslesenMusteriDto>> EslesenMusterilerAsync(int ilanId, CancellationToken ct = default) =>
        OkuAsync<List<EslesenMusteriDto>>(HttpMethod.Get, $"/api/ilanlar/{ilanId}/eslesen-musteriler", null, ct);

    public Task<List<MusteriDto>> MusterilerAsync(string? arama = null, CancellationToken ct = default) =>
        OkuAsync<List<MusteriDto>>(HttpMethod.Get, "/api/musteriler" + Sorgu(("q", arama)), null, ct);
    public Task<MusteriDto> MusteriEkleAsync(MusteriDto d, CancellationToken ct = default) => OkuAsync<MusteriDto>(HttpMethod.Post, "/api/musteriler", d, ct);
    public Task<MusteriDto> MusteriGuncelleAsync(int id, MusteriDto d, CancellationToken ct = default) => OkuAsync<MusteriDto>(HttpMethod.Put, $"/api/musteriler/{id}", d, ct);
    public Task MusteriSilAsync(int id, CancellationToken ct = default) => GonderSadeceAsync(HttpMethod.Delete, $"/api/musteriler/{id}", ct);
    public Task<List<EslesenIlanDto>> EslesenIlanlarAsync(int musteriId, CancellationToken ct = default) =>
        OkuAsync<List<EslesenIlanDto>>(HttpMethod.Get, $"/api/musteriler/{musteriId}/eslesen-ilanlar", null, ct);

    public async Task<PdfSonuc> PortfoyOlusturAsync(int musteriId, IEnumerable<int> ilanIdleri, CancellationToken ct = default)
    {
        var govde = new PortfoyOlusturDto { MusteriId = musteriId, IlanIdleri = ilanIdleri.ToList() };
        using var yanit = await GonderAsync(HttpMethod.Post, "/api/portfoyler", JsonContent.Create(govde, options: Json), ct);
        var bayt = await yanit.Content.ReadAsByteArrayAsync(ct);
        var ad = yanit.Content.Headers.ContentDisposition?.FileNameStar ?? yanit.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? $"portfoy-{DateTime.Now:yyyyMMdd-HHmmss}.pdf";
        return new PdfSonuc(bayt, ad);
    }

    public Task<List<EvSahibiDto>> EvSahipleriAsync(CancellationToken ct = default) => OkuAsync<List<EvSahibiDto>>(HttpMethod.Get, "/api/ev-sahipleri", null, ct);
    public Task<EvSahibiDto> EvSahibiEkleAsync(EvSahibiDto d, CancellationToken ct = default) => OkuAsync<EvSahibiDto>(HttpMethod.Post, "/api/ev-sahipleri", d, ct);
    public Task<EvSahibiDto> EvSahibiGuncelleAsync(int id, EvSahibiDto d, CancellationToken ct = default) => OkuAsync<EvSahibiDto>(HttpMethod.Put, $"/api/ev-sahipleri/{id}", d, ct);
    public Task EvSahibiSilAsync(int id, CancellationToken ct = default) => GonderSadeceAsync(HttpMethod.Delete, $"/api/ev-sahipleri/{id}", ct);

    public Task<List<RandevuDto>> RandevularAsync(RandevuDurumu? durum = null, DateOnly? tarih = null, CancellationToken ct = default) =>
        OkuAsync<List<RandevuDto>>(HttpMethod.Get, "/api/randevular" + Sorgu(("durum", durum is null ? null : Ad(durum.Value)),
            ("tarih", tarih?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))), null, ct);
    public Task<RandevuDto> RandevuOnaylaAsync(int id, CancellationToken ct = default) => OkuAsync<RandevuDto>(HttpMethod.Patch, $"/api/randevular/{id}/onayla", null, ct);
    public Task<RandevuDto> RandevuReddetAsync(int id, CancellationToken ct = default) => OkuAsync<RandevuDto>(HttpMethod.Patch, $"/api/randevular/{id}/reddet", null, ct);
    public Task<RandevuDto> RandevuEkleAsync(RandevuEkleDto d, CancellationToken ct = default) => OkuAsync<RandevuDto>(HttpMethod.Post, "/api/randevular", d, ct);

    public Task<List<MusaitSaatDto>> MusaitSaatlerAsync(CancellationToken ct = default) => OkuAsync<List<MusaitSaatDto>>(HttpMethod.Get, "/api/musait-saatler", null, ct);
    public Task<List<MusaitSaatDto>> MusaitSaatleriKaydetAsync(List<MusaitSaatDto> liste, CancellationToken ct = default) =>
        OkuAsync<List<MusaitSaatDto>>(HttpMethod.Put, "/api/musait-saatler", liste, ct);
}
