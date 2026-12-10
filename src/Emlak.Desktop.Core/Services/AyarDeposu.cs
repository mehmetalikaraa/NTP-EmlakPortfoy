using System.Text.Json;

namespace Emlak.Desktop.Core.Services;

public class UygulamaAyarlari
{
    public string ApiAdresi { get; set; } = AyarDeposu.VarsayilanAdres;
    public string? SonKullanici { get; set; }
}

/// <summary>Ayarları kullanıcı klasöründeki (%APPDATA%\Emlak\ayarlar.json) JSON dosyasında saklar.</summary>
public class AyarDeposu
{
    public const string VarsayilanAdres = "http://localhost:5080";
    private static readonly JsonSerializerOptions Secenekler = new() { WriteIndented = true };

    /// <summary>Eski sürümün varsayılanı (5235) kayıtlı kalmışsa yeni varsayılana çevrilir.</summary>
    private static bool EskiVarsayilanMi(string adres) =>
        adres.Trim().TrimEnd('/').Equals("http://localhost:5235", StringComparison.OrdinalIgnoreCase);

    public string DosyaYolu { get; }

    public AyarDeposu(string? dosyaYolu = null)
    {
        DosyaYolu = dosyaYolu ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Emlak", "ayarlar.json");
    }

    public UygulamaAyarlari Yukle()
    {
        try
        {
            if (!File.Exists(DosyaYolu)) return new UygulamaAyarlari();
            var a = JsonSerializer.Deserialize<UygulamaAyarlari>(File.ReadAllText(DosyaYolu));
            if (a is null) return new UygulamaAyarlari();
            if (string.IsNullOrWhiteSpace(a.ApiAdresi) || EskiVarsayilanMi(a.ApiAdresi)) a.ApiAdresi = VarsayilanAdres;
            return a;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new UygulamaAyarlari(); // bozuk dosya: varsayılanlarla devam
        }
    }

    public void Kaydet(UygulamaAyarlari ayarlar)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DosyaYolu)!);
        File.WriteAllText(DosyaYolu, JsonSerializer.Serialize(ayarlar, Secenekler));
    }

    /// <summary>Adresi doğrular ve normalleştirir (sondaki '/' atılır). Geçersizse null.</summary>
    public static string? AdresDuzelt(string? girdi)
    {
        var s = girdi?.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        if (!s.Contains("://")) s = "http://" + s;
        if (!Uri.TryCreate(s, UriKind.Absolute, out var u) || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)) return null;
        return u.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }
}
