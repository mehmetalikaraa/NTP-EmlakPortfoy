namespace Emlak.Data.YapayZeka;

/// <summary>Sağlayıcı yapılandırması. Anahtar yalnızca ortam değişkenlerinden okunur, koda yazılmaz.</summary>
public sealed record YapayZekaAyarlari(string Saglayici, string? ApiAnahtari, string? Model = null)
{
    public bool AnahtarVar => !string.IsNullOrWhiteSpace(ApiAnahtari);

    /// <summary>EMLAK_AI_SAGLAYICI (gemini|claude), GEMINI_API_KEY, ANTHROPIC_API_KEY, opsiyonel EMLAK_AI_MODEL.</summary>
    public static YapayZekaAyarlari OrtamdanOku(Func<string, string?>? oku = null)
    {
        oku ??= Environment.GetEnvironmentVariable;
        var gemini = Temiz(oku("GEMINI_API_KEY"));
        var claude = Temiz(oku("ANTHROPIC_API_KEY"));
        var secim = Temiz(oku("EMLAK_AI_SAGLAYICI"))?.ToLowerInvariant();
        var model = Temiz(oku("EMLAK_AI_MODEL"));

        if (secim is null)
            secim = gemini is not null ? "gemini" : claude is not null ? "claude" : "gemini";
        else if (secim != "gemini" && secim != "claude")
            secim = "gemini";

        return new YapayZekaAyarlari(secim, secim == "claude" ? claude : gemini, model);
    }

    private static string? Temiz(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // Anahtarın yanlışlıkla loglanmasını önler.
    public override string ToString() => $"YapayZekaAyarlari {{ Saglayici = {Saglayici}, AnahtarVar = {AnahtarVar}, Model = {Model} }}";
}
