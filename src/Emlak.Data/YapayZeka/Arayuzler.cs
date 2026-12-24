using Emlak.Data.Models;
using Emlak.Data.Services;

namespace Emlak.Data.YapayZeka;

/// <summary>Doğal dil sorgusundan çıkarılan yapılandırılmış arama kriterleri. Boş alan = kriter yok.</summary>
public record AramaKriterleri(string? Tur, decimal? MinFiyat, decimal? MaxFiyat, string? Il, string? Ilce,
    int? MinOda, int? MaxOda, int? MinM2, int? MaxM2, string? Tip);

public enum SohbetRolu { Kullanici, Asistan }

/// <summary>Sohbetteki bir mesaj. Asistan metni ham hâlidir: kişiler [M12] koduyla geçer, telefon içermez.</summary>
public sealed record SohbetMesaji(SohbetRolu Rol, string Metin);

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
    /// <summary>Soruyu yalnızca verilen veri özetine (<see cref="SohbetVerisi.Metin"/>) dayanarak yanıtlar. Yanıtta kişiler [M12] koduyla geçer.</summary>
    Task<string> SohbetYanitlaAsync(IReadOnlyList<SohbetMesaji> gecmis, string soru, string veri, CancellationToken ct = default);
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
