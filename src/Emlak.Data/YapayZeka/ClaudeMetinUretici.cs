using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Emlak.Data.YapayZeka;

/// <summary>Anthropic Messages API. Anahtar x-api-key başlığında gider.</summary>
public sealed class ClaudeMetinUretici : IMetinUretici
{
    public const string VarsayilanModel = "claude-haiku-4-5";
    private readonly HttpClient _http;
    private readonly string _anahtar;
    private readonly string _model;

    public ClaudeMetinUretici(HttpClient http, string apiAnahtari, string? model = null)
    {
        _http = http;
        _anahtar = apiAnahtari;
        _model = string.IsNullOrWhiteSpace(model) ? VarsayilanModel : model.Trim();
    }

    public async Task<string> UretAsync(string sistemTalimati, string kullaniciMetni, CancellationToken ct = default)
    {
        var govde = new JsonObject
        {
            ["model"] = _model,
            ["max_tokens"] = 1024,
            ["system"] = sistemTalimati,
            ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = kullaniciMetni })
        };
        using var istek = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
        {
            Content = new StringContent(govde.ToJsonString(), Encoding.UTF8, "application/json")
        };
        istek.Headers.TryAddWithoutValidation("x-api-key", _anahtar);
        istek.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");

        var yanit = await HttpYardimci.GonderAsync(_http, istek, "Claude", ct).ConfigureAwait(false);
        try
        {
            using var doc = JsonDocument.Parse(yanit);
            var metin = new StringBuilder();
            if (doc.RootElement.TryGetProperty("content", out var bloklar) && bloklar.ValueKind == JsonValueKind.Array)
                foreach (var b in bloklar.EnumerateArray())
                    if (b.TryGetProperty("type", out var tip) && tip.GetString() == "text"
                        && b.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
                        metin.Append(t.GetString());
            if (metin.Length == 0) throw new YapayZekaHatasi("Claude boş yanıt döndürdü.");
            return metin.ToString();
        }
        catch (JsonException)
        {
            throw new YapayZekaHatasi("Claude yanıtı okunamadı (beklenmeyen biçim).");
        }
    }
}
