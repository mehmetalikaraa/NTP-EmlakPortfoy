using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace Emlak.Data.Services;

/// <summary>Haritadan seçilen noktanın çözülmüş adresi. Bulunamayan alanlar null kalır.</summary>
public sealed record CozulmusAdres(string? Il, string? Ilce, string? Mahalle, string? Sokak);

/// <summary>
/// Ters geokodlama (enlem/boylam → il, ilçe, mahalle, sokak): OpenStreetMap Nominatim.
/// Kullanım politikasına uyar: kendini tanıtan User-Agent, saniyede en fazla 1 istek, aynı nokta için önbellek.
/// Ağ hatasında ya da sonuç yoksa null döner; çağıran taraf alanları elle doldurmaya devam edebilir.
/// </summary>
public static class AdresCozumleyici
{
    private const string KullaniciAjani = "EmlakPortfoy/1.0 (universite ders projesi; +https://github.com/mehmetalikaraa/NTP-EmlakPortfoy)";
    private static readonly HttpClient Istemci = IstemciOlustur();
    private static readonly SemaphoreSlim Kilit = new(1, 1);
    private static readonly Dictionary<string, CozulmusAdres> Onbellek = new();
    private static DateTime _sonIstek = DateTime.MinValue;

    private static HttpClient IstemciOlustur()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(KullaniciAjani);
        c.DefaultRequestHeaders.AcceptLanguage.ParseAdd("tr");
        return c;
    }

    public static async Task<CozulmusAdres?> CozAsync(double enlem, double boylam, CancellationToken ct = default)
    {
        if (enlem is < -90 or > 90 || boylam is < -180 or > 180) return null;
        var anahtar = string.Create(CultureInfo.InvariantCulture, $"{Math.Round(enlem, 4)};{Math.Round(boylam, 4)}");
        await Kilit.WaitAsync(ct);
        try
        {
            lock (Onbellek) if (Onbellek.TryGetValue(anahtar, out var onceki)) return onceki;
            var bekle = _sonIstek.AddMilliseconds(1100) - DateTime.UtcNow;
            if (bekle > TimeSpan.Zero) await Task.Delay(bekle, ct);
            _sonIstek = DateTime.UtcNow;
            var url = string.Create(CultureInfo.InvariantCulture,
                $"https://nominatim.openstreetmap.org/reverse?format=jsonv2&addressdetails=1&zoom=18&accept-language=tr&lat={enlem}&lon={boylam}");
            using var yanit = await Istemci.GetAsync(url, ct);
            if (!yanit.IsSuccessStatusCode) return null;
            var sonuc = Ayristir(await yanit.Content.ReadAsStringAsync(ct));
            if (sonuc is not null) lock (Onbellek) { if (Onbellek.Count > 500) Onbellek.Clear(); Onbellek[anahtar] = sonuc; }
            return sonuc;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            return null;
        }
        finally { Kilit.Release(); }
    }

    /// <summary>Nominatim "address" nesnesini il/ilçe/mahalle/sokak alanlarına eşler (herkese açık: test edilebilsin).</summary>
    public static CozulmusAdres? Ayristir(string json)
    {
        using var belge = JsonDocument.Parse(json);
        if (!belge.RootElement.TryGetProperty("address", out var a) || a.ValueKind != JsonValueKind.Object) return null;
        string? Al(params string[] anahtarlar)
        {
            foreach (var k in anahtarlar)
                if (a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()))
                    return v.GetString()!.Trim();
            return null;
        }
        // Türkiye'de il "province" (bazen "state"), ilçe "county"/"city_district"/"town"; büyükşehirde "city" il ile aynı olabilir.
        var il = Al("province", "state", "city");
        var ilce = Al("county", "city_district", "town", "district");
        if (ilce is null || string.Equals(ilce, il, StringComparison.OrdinalIgnoreCase)) ilce = Al("city_district", "town", "municipality") ?? ilce;
        var mahalle = MahalleSadelestir(Al("suburb", "neighbourhood", "quarter", "village", "hamlet"));
        var sokak = Al("road", "pedestrian", "residential", "footway");
        if (il is null && ilce is null && mahalle is null && sokak is null) return null;
        return new CozulmusAdres(IlSadelestir(il), ilce, mahalle, sokak);
    }

    private static string? IlSadelestir(string? il) =>
        il is null ? null : il.EndsWith(" İli", StringComparison.Ordinal) ? il[..^4] : il;

    private static string? MahalleSadelestir(string? m)
    {
        if (m is null) return null;
        foreach (var ek in new[] { " Mahallesi", " Mah.", " Mah" })
            if (m.EndsWith(ek, StringComparison.OrdinalIgnoreCase)) return m[..^ek.Length].Trim();
        return m;
    }
}
