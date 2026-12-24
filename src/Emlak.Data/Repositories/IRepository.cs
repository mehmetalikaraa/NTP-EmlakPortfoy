using System.Linq.Expressions;
using Emlak.Data.Models;
using Emlak.Shared;

namespace Emlak.Data.Repositories;

/// <summary>Genel CRUD + filtre + sayfalama sözleşmesi. Her varlık BaseEntity'den türer.</summary>
public interface IRepository<T> where T : BaseEntity
{
    Task<T?> GetirAsync(int id, CancellationToken ct = default);
    Task<List<T>> ListeleAsync(Expression<Func<T, bool>>? filtre = null, CancellationToken ct = default);
    Task<SayfaliSonuc<T>> SayfaliListeleAsync(Expression<Func<T, bool>>? filtre, int sayfa, int sayfaBoyutu, CancellationToken ct = default);
    Task<int> SayAsync(Expression<Func<T, bool>>? filtre = null, CancellationToken ct = default);
    Task<bool> VarMiAsync(Expression<Func<T, bool>> filtre, CancellationToken ct = default);
    Task EkleAsync(T varlik, CancellationToken ct = default);
    Task GuncelleAsync(T varlik, CancellationToken ct = default);
    Task SilAsync(T varlik, CancellationToken ct = default);
}

public interface IIlanRepository : IRepository<Ilan>
{
    Task<SayfaliSonuc<Ilan>> AraAsync(IlanFiltre filtre, int sayfa, int sayfaBoyutu, CancellationToken ct = default);
    Task<Ilan?> DetayliGetirAsync(int id, bool izle = false, CancellationToken ct = default);
    Task<Ilan?> KodlaGetirAsync(string herkeseAcikKod, CancellationToken ct = default);
    Task<List<Ilan>> AktifIlanlarAsync(IlanTuru? tur, CancellationToken ct = default);
    Task<List<Ilan>> DetayliListeleAsync(IReadOnlyCollection<int> idler, CancellationToken ct = default);
    /// <summary>Benzersiz herkese açık kodu üreterek ekler; kod çakışırsa yeniden dener.</summary>
    Task KodlaEkleAsync(Ilan ilan, CancellationToken ct = default);
}

public interface IMusteriRepository : IRepository<Musteri>
{
    Task<List<Musteri>> AraAsync(string? ad, CancellationToken ct = default);
}

public interface IEvSahibiRepository : IRepository<EvSahibi> { }

public interface IRandevuRepository : IRepository<Randevu>
{
    Task<Randevu?> DetayliGetirAsync(int id, CancellationToken ct = default);
    Task<List<Randevu>> FiltreliListeleAsync(RandevuDurumu? durum, DateTime? gunBasUtc, DateTime? gunBitUtc, CancellationToken ct = default);
    /// <summary>Bekleyen/onaylı randevularla [bas, bit) aralığı çakışıyor mu? (haricId: kendi kaydı)</summary>
    /// <remarks>Çakışma emlakçı bazlıdır: yalnızca <paramref name="emlakciId"/> emlakçısının randevularına bakılır.</remarks>
    Task<bool> CakisanVarMiAsync(int? emlakciId, DateTime basUtc, DateTime bitUtc, int? haricId = null, CancellationToken ct = default);
    /// <summary>Emlakçının bekleyen/onaylı randevularının dolu aralıkları (herkese açık slot hesabı için de kullanılır).</summary>
    Task<List<(DateTime Bas, DateTime Bit)>> MesgulAraliklarAsync(int? emlakciId, DateTime basUtc, DateTime bitUtc, CancellationToken ct = default);
    /// <summary>İlanın henüz bitmemiş bekleyen/onaylı randevuları (izlenir; ilan kapanınca iptal etmek için).</summary>
    Task<List<Randevu>> IlaninAcikRandevulariAsync(int ilanId, DateTime simdiUtc, CancellationToken ct = default);
    Task<List<Randevu>> AktifRandevularAsync(DateTime basUtc, DateTime bitUtc, CancellationToken ct = default);
}

public interface IPortfoyRepository : IRepository<Portfoy>
{
    Task<List<Portfoy>> GecmisAsync(CancellationToken ct = default);
}

/// <summary>İlan arama ölçütleri; boş alanlar yok sayılır.</summary>
public record IlanFiltre
{
    public IlanDurumu? Durum { get; init; }
    public IlanTuru? Tur { get; init; }
    public IlanTipi? Tip { get; init; }
    public string? Il { get; init; }
    public string? Ilce { get; init; }
    public decimal? MinFiyat { get; init; }
    public decimal? MaxFiyat { get; init; }
    /// <summary>Başlıkta aranan metin.</summary>
    public string? Metin { get; init; }
    /// <summary>Doluysa yalnızca bu emlakçının ilanları (İlanlarım).</summary>
    public int? EmlakciId { get; init; }
}
