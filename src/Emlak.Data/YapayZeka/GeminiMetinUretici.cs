using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Emlak.Data.YapayZeka;

/// <summary>Google Gemini REST (generateContent). Anahtar x-goog-api-key başlığında gider; URL'ye ve gövdeye yazılmaz.</summary>
public sealed class GeminiMetinUretici : IJsonMetinUretici
{
    /// <summary>Google'ın kendi güncellediği takma ad: eski sürümler (ör. gemini-2.0-flash) kapatılınca kod bozulmaz. EMLAK_AI_MODEL ile değiştirilebilir.</summary>
    public const string VarsayilanModel = "gemini-flash-lite-latest";
    private readonly HttpClient _http;
    private readonly string _anahtar;
    private readonly string _model;

    public GeminiMetinUretici(HttpClient http, string apiAnahtari, string? model = null)
    {
        _http = http;
        _anahtar = apiAnahtari;
        _model = string.IsNullOrWhiteSpace(model) ? VarsayilanModel : model.Trim();
    }

    public Task<string> UretAsync(string sistemTalimati, string kullaniciMetni, CancellationToken ct = default) =>
        CalistirAsync(sistemTalimati, kullaniciMetni, false, ct);

    public Task<string> UretJsonAsync(string sistemTalimati, string kullaniciMetni, CancellationToken ct = default) =>
        CalistirAsync(sistemTalimati, kullaniciMetni, true, ct);

    private async Task<string> CalistirAsync(string sistem, string kullanici, bool json, CancellationToken ct)
    {
        var govde = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = sistem }) },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = kullanici })
            })
        };
        var uretim = new JsonObject { ["temperature"] = json ? 0.0 : 0.4 };
        if (json) uretim["responseMimeType"] = "application/json";
        govde["generationConfig"] = uretim;

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(_model)}:generateContent";
        using var istek = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(govde.ToJsonString(), Encoding.UTF8, "application/json")
        };
        istek.Headers.TryAddWithoutValidation("x-goog-api-key", _anahtar);

        var yanit = await HttpYardimci.GonderAsync(_http, istek, "Gemini", ct).ConfigureAwait(false);
        try
        {
            using var doc = JsonDocument.Parse(yanit);
            var metin = new StringBuilder();
            if (doc.RootElement.TryGetProperty("candidates", out var adaylar) && adaylar.ValueKind == JsonValueKind.Array
                && adaylar.GetArrayLength() > 0
                && adaylar[0].TryGetProperty("content", out var icerik)
                && icerik.TryGetProperty("parts", out var parcalar) && parcalar.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in parcalar.EnumerateArray())
                    if (p.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                        metin.Append(t.GetString());
            }
            if (metin.Length == 0) throw new YapayZekaHatasi("Gemini boş yanıt döndürdü (içerik filtrelenmiş olabilir).");
            return metin.ToString();
        }
        catch (JsonException)
        {
            throw new YapayZekaHatasi("Gemini yanıtı okunamadı (beklenmeyen biçim).");
        }
    }
}
