using System.Text.Json;

namespace Emlak.WinForms.Core.Ayarlar;

/// <summary>Ayar deposu sözleşmesi (test ve ileride farklı depolar için).</summary>
public interface IBaglantiAyarDeposu
{
    /// <summary>Etkin bağlantı dizesi (ortam değişkeni önceliklidir); yoksa null.</summary>
    string? BaglantiDizesiniCoz();
    BaglantiAyarlari? Yukle();
    void Kaydet(BaglantiAyarlari ayarlar, bool parolayiKaydet);
}

/// <summary>
/// Bağlantı ayarlarını %APPDATA%\Emlak\winforms.json dosyasında tutar.
/// EMLAK_DB ortam değişkeni tanımlıysa her zaman o kullanılır. Parola, kullanıcı "kaydet" demedikçe yazılmaz.
/// </summary>
public sealed class BaglantiAyarDeposu : IBaglantiAyarDeposu
{
    public const string OrtamDegiskeni = "EMLAK_DB";
    private static readonly JsonSerializerOptions JsonSecenekleri = new() { WriteIndented = true };

    private readonly Func<string, string?> _ortam;
    private readonly Func<string?> _gomulu;

    public string DosyaYolu { get; }

    /// <param name="gomuluBaglanti">Uygulamanın içine paketlenmiş bulut veritabanı bağlantısı (yoksa null döner).</param>
    public BaglantiAyarDeposu(string? dosyaYolu = null, Func<string, string?>? ortamOkuyucu = null, Func<string?>? gomuluBaglanti = null)
    {
        DosyaYolu = dosyaYolu ?? VarsayilanDosyaYolu();
        _ortam = ortamOkuyucu ?? Environment.GetEnvironmentVariable;
        _gomulu = gomuluBaglanti ?? (() => null);
    }

    public static string VarsayilanDosyaYolu() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Emlak", "winforms.json");

    /// <summary>
    /// Sıra: EMLAK_DB ortam değişkeni; uygulamaya paketlenmiş bulut bağlantısı (emlakçının hiçbir şey kurmasına gerek
    /// kalmaz); dosyadaki ayarlardan üretilen dize. Hiçbiri yoksa null.
    /// </summary>
    public string? BaglantiDizesiniCoz()
    {
        var env = _ortam(OrtamDegiskeni);
        if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
        var gomulu = _gomulu();
        if (!string.IsNullOrWhiteSpace(gomulu)) return gomulu.Trim();
        var ayar = Yukle();
        if (ayar is null || ayar.Dogrula().Count > 0) return null;
        return ayar.BaglantiDizesiOlustur();
    }

    public BaglantiAyarlari? Yukle()
    {
        try
        {
            if (!File.Exists(DosyaYolu)) return null;
            var kayit = JsonSerializer.Deserialize<Kayit>(File.ReadAllText(DosyaYolu));
            if (kayit is null) return null;
            return new BaglantiAyarlari
            {
                Sunucu = kayit.Sunucu ?? "localhost",
                Port = kayit.Port ?? BaglantiAyarlari.VarsayilanPort,
                Veritabani = kayit.Veritabani ?? "",
                Kullanici = kayit.Kullanici ?? "",
                Parola = kayit.Parola ?? ""
            };
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null; // bozuk/okunamayan dosya: ayarlar yokmuş gibi davranılır, uygulama bağlantı penceresini açar.
        }
    }

    public void Kaydet(BaglantiAyarlari ayarlar, bool parolayiKaydet)
    {
        ArgumentNullException.ThrowIfNull(ayarlar);
        var klasor = Path.GetDirectoryName(DosyaYolu);
        if (!string.IsNullOrEmpty(klasor)) Directory.CreateDirectory(klasor);
        var kayit = new Kayit
        {
            Sunucu = ayarlar.Sunucu, Port = ayarlar.Port, Veritabani = ayarlar.Veritabani, Kullanici = ayarlar.Kullanici,
            Parola = parolayiKaydet ? ayarlar.Parola : null
        };
        File.WriteAllText(DosyaYolu, JsonSerializer.Serialize(kayit, JsonSecenekleri));
    }

    private sealed class Kayit
    {
        public string? Sunucu { get; set; }
        public int? Port { get; set; }
        public string? Veritabani { get; set; }
        public string? Kullanici { get; set; }
        public string? Parola { get; set; }
    }
}
