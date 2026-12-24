using System.Globalization;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Data.Services;
using Emlak.Data.YapayZeka;
using Emlak.Shared;

namespace Emlak.WinForms.Ai;

/// <summary>
/// Yapay zeka ile ilgili TÜM çağrıların toplandığı ince katman. Formlar IYapayZekaServisi'ni doğrudan bilmez;
/// servis yoksa ya da anahtar tanımlı değilse Türkçe bilgi veren bir istisna (YapayZekaHatasi) fırlatır, uygulama çökmez.
/// </summary>
public sealed class AiEntegrasyonu
{
    private const string AnahtarYokMesaji =
        "Yapay zeka kullanılamıyor: GEMINI_API_KEY ortam değişkeni tanımlı değil. Anahtarı tanımlayıp uygulamayı yeniden başlatın.";

    private readonly IYapayZekaServisi? _servis;
    private readonly string? _baslatmaHatasi;

    public AiEntegrasyonu(IYapayZekaServisi? servis, string? baslatmaHatasi = null)
    {
        _servis = servis;
        _baslatmaHatasi = baslatmaHatasi;
    }

    /// <summary>Ortam değişkenlerinden servisi kurar. Kurulum başarısız olursa devre dışı bir örnek döner.</summary>
    public static AiEntegrasyonu Olustur()
    {
        try
        {
            // TODO(birleştirme): Fabrika sınıf/yöntem adı değişirse yalnızca bu satır güncellenir.
            // YapayZekaFabrikasi.Olustur(), YapayZekaAyarlari.OrtamdanOku() ile bir IYapayZekaServisi döndürür.
            return new AiEntegrasyonu(YapayZekaFabrikasi.Olustur());
        }
        catch (Exception e)
        {
            return new AiEntegrasyonu(null, "Yapay zeka servisi başlatılamadı: " + e.Message);
        }
    }

    public bool Etkin => _servis?.Etkin == true;

    /// <summary>Arayüzde (durum çubuğu, sayfa üstü) gösterilen kısa durum metni.</summary>
    public string DurumMetni => Etkin
        ? "Yapay zeka asistanı etkin."
        : _baslatmaHatasi ?? AnahtarYokMesaji;

    private IYapayZekaServisi EtkinServis() =>
        _servis is { Etkin: true } s ? s : throw new YapayZekaHatasi(_baslatmaHatasi ?? AnahtarYokMesaji);

    public Task<AramaKriterleri> KriterCikarAsync(string metin, CancellationToken ct = default) =>
        EtkinServis().DogalDildenKriterCikarAsync(metin, ct);

    public Task<string> IlanAciklamasiUretAsync(Ilan ilan, CancellationToken ct = default) =>
        EtkinServis().IlanAciklamasiUretAsync(ilan, ct);

    public Task<string> PortfoyNotuUretAsync(Musteri musteri, IReadOnlyList<Ilan> ilanlar, CancellationToken ct = default) =>
        EtkinServis().PortfoyNotuUretAsync(musteri, ilanlar, ct);

    public Task<string> EslesmeGerekcesiUretAsync(Musteri musteri, Ilan ilan, int uyum, EslesmeNedenleri nedenler, CancellationToken ct = default) =>
        EtkinServis().EslesmeGerekcesiUretAsync(musteri, ilan, uyum, nedenler, ct);

    public Task<string> IlanAnaliziYorumlaAsync(IlanAnalizi analiz, CancellationToken ct = default) =>
        EtkinServis().IlanAnaliziYorumlaAsync(analiz, ct);

    public Task<string> SohbetYanitlaAsync(IReadOnlyList<SohbetMesaji> gecmis, string soru, string veri, CancellationToken ct = default) =>
        EtkinServis().SohbetYanitlaAsync(gecmis, soru, veri, ct);

    // ---- Kriter yardımcıları (Emlak.Data.YapayZeka uzantılarını sarar) ----

    public static IlanFiltre FiltreOlustur(AramaKriterleri kriter) =>
        kriter.ToIlanFiltre() with { Durum = IlanDurumu.Aktif };

    /// <summary>IlanFiltre'nin karşılamadığı oda ve m² kriterlerini bellekte uygular.</summary>
    public static bool OdaVeM2Uyar(AramaKriterleri kriter, Ilan ilan) => kriter.OdaVeM2Uyar(ilan);

    public static AramaKriterleri KriterOlustur(string? tur, decimal? minFiyat, decimal? maxFiyat, string? il, string? ilce,
        int? minOda, int? maxOda, int? minM2, int? maxM2, string? tip) =>
        new(Tur: Bos(tur), MinFiyat: minFiyat, MaxFiyat: maxFiyat, Il: Bos(il), Ilce: Bos(ilce),
            MinOda: minOda, MaxOda: maxOda, MinM2: minM2, MaxM2: maxM2, Tip: Bos(tip));

    /// <summary>"Satılık" / "SATILIK" / "satilik" -> "satilik" (kriter düzenleyici seçimi için).</summary>
    public static string? Normallestir(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        return s.Trim().ToLower(CultureInfo.GetCultureInfo("tr-TR"))
            .Replace('ı', 'i').Replace('ş', 's').Replace('ğ', 'g').Replace('ü', 'u').Replace('ö', 'o').Replace('ç', 'c');
    }

    private static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
