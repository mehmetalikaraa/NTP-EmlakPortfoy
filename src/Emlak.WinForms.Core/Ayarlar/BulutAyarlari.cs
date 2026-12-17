using System.Text.Json;

namespace Emlak.WinForms.Core.Ayarlar;

/// <summary>
/// Yayın sırasında uygulamanın içine gömülen bulut ayarları (bulut.json). Dosya repoya konmaz (parola içerir);
/// yoksa uygulama eskisi gibi kayıtlı/yerel bağlantıyı kullanır.
/// </summary>
public sealed record BulutAyarlari(string? Veritabani, string? SiteAdresi)
{
    public const string KaynakAdi = "bulut.json";

    /// <summary>JSON metnini çözer; boş ya da bozuksa null.</summary>
    public static BulutAyarlari? Coz(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var d = JsonDocument.Parse(json);
            string? Oku(string ad) => d.RootElement.TryGetProperty(ad, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            var a = new BulutAyarlari(Oku("veritabani"), Oku("siteAdresi"));
            return string.IsNullOrWhiteSpace(a.Veritabani) && string.IsNullOrWhiteSpace(a.SiteAdresi) ? null : a;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Verilen derlemeye gömülü bulut.json'u okur.</summary>
    public static BulutAyarlari? Yukle(System.Reflection.Assembly derleme)
    {
        using var akis = derleme.GetManifestResourceStream(KaynakAdi);
        if (akis is null) return null;
        using var okuyucu = new StreamReader(akis);
        return Coz(okuyucu.ReadToEnd());
    }
}
