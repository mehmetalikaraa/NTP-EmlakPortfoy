using System.Text.Json;

namespace Emlak.WinForms.Core.Ayarlar;

/// <summary>Kullanıcı tercihleri: ilan sayfası adresi (PDF'teki QR/link için), emlakçı adı ve görünüm teması.</summary>
public sealed class UygulamaTercihleri
{
    public const string VarsayilanGenelUrl = "http://localhost:5080";
    public const string VarsayilanTema = "WXI";

    public string GenelUrl { get; set; } = VarsayilanGenelUrl;
    public string EmlakciAdi { get; set; } = "Emlak Danışmanı";
    public string Tema { get; set; } = VarsayilanTema;
    /// <summary>Giriş penceresinde hazır gelen, en son giriş yapan emlakçının kullanıcı adı.</summary>
    public string? SonKullaniciAdi { get; set; }

    public string IlanAdresi(string herkeseAcikKod) => $"{GenelUrl.TrimEnd('/')}/i/{herkeseAcikKod}";
}

/// <summary>Tercihleri %APPDATA%\Emlak\winforms-tercihler.json dosyasında saklar. Gizli bilgi içermez.</summary>
public sealed class TercihDeposu
{
    private static readonly JsonSerializerOptions Secenekler = new() { WriteIndented = true };
    public string DosyaYolu { get; }

    public TercihDeposu(string? dosyaYolu = null)
    {
        DosyaYolu = dosyaYolu ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Emlak", "winforms-tercihler.json");
    }

    public UygulamaTercihleri Yukle()
    {
        try
        {
            if (File.Exists(DosyaYolu) && JsonSerializer.Deserialize<UygulamaTercihleri>(File.ReadAllText(DosyaYolu)) is { } t)
            {
                if (string.IsNullOrWhiteSpace(t.GenelUrl)) t.GenelUrl = UygulamaTercihleri.VarsayilanGenelUrl;
                if (string.IsNullOrWhiteSpace(t.EmlakciAdi)) t.EmlakciAdi = "Emlak Danışmanı";
                if (string.IsNullOrWhiteSpace(t.Tema)) t.Tema = UygulamaTercihleri.VarsayilanTema;
                return t;
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { /* varsayılanlara dön */ }
        return new UygulamaTercihleri();
    }

    public void Kaydet(UygulamaTercihleri tercihler)
    {
        ArgumentNullException.ThrowIfNull(tercihler);
        var klasor = Path.GetDirectoryName(DosyaYolu);
        if (!string.IsNullOrEmpty(klasor)) Directory.CreateDirectory(klasor);
        File.WriteAllText(DosyaYolu, JsonSerializer.Serialize(tercihler, Secenekler));
    }
}
