using Emlak.Data.Models;
using Emlak.Data.Services;

namespace Emlak.Data.YapayZeka;

/// <summary>Doğal dil sorgusundan çıkarılan yapılandırılmış arama kriterleri. Boş alan = kriter yok.</summary>
public record AramaKriterleri(string? Tur, decimal? MinFiyat, decimal? MaxFiyat, string? Il, string? Ilce,
    int? MinOda, int? MaxOda, int? MinM2, int? MaxM2, string? Tip);

/// <summary>Uygulamanın kullandığı yapay zeka özellikleri.</summary>
public interface IYapayZekaServisi
{
    bool Etkin { get; }
    string SaglayiciAdi { get; }
    Task<AramaKriterleri> DogalDildenKriterCikarAsync(string metin, CancellationToken ct = default);
    Task<string> IlanAciklamasiUretAsync(Ilan ilan, CancellationToken ct = default);
    Task<string> PortfoyNotuUretAsync(Musteri musteri, IReadOnlyList<Ilan> ilanlar, CancellationToken ct = default);
    /// <summary>Müşteri-ilan eşleşmesi için emlakçının müşteriye söyleyebileceği 2-3 cümlelik gerekçe.</summary>
    Task<string> EslesmeGerekcesiUretAsync(Musteri musteri, Ilan ilan, int uyum, EslesmeNedenleri nedenler, CancellationToken ct = default);
    /// <summary>Hesaplanmış fiyat/performans analizini emlakçıya öneri diliyle yorumlar.</summary>
    Task<string> IlanAnaliziYorumlaAsync(IlanAnalizi analiz, CancellationToken ct = default);
}

/// <summary>LLM sağlayıcı soyutlaması.</summary>
public interface IMetinUretici
{
    Task<string> UretAsync(string sistemTalimati, string kullaniciMetni, CancellationToken ct = default);
}

/// <summary>JSON çıktı modunu destekleyen sağlayıcılar için opsiyonel genişletme.</summary>
public interface IJsonMetinUretici : IMetinUretici
{
    Task<string> UretJsonAsync(string sistemTalimati, string kullaniciMetni, CancellationToken ct = default);
}
