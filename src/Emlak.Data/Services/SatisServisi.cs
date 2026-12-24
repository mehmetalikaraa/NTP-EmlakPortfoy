using Emlak.Data.Models;
using Emlak.Shared;

namespace Emlak.Data.Services;

public class SatisServisi : ISatisServisi
{
    private readonly EmlakDbContext _db;
    private readonly IIlanServisi _ilanlar;
    private readonly TimeProvider _zaman;

    public SatisServisi(EmlakDbContext db, IIlanServisi ilanlar, TimeProvider zaman) { _db = db; _ilanlar = ilanlar; _zaman = zaman; }

    public Task<Satis> KapatAsync(SatisKapatDto dto, CancellationToken ct = default) => throw new NotImplementedException();
    public Task GeriAlAsync(int id, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<List<Satis>> ListeleAsync(DateOnly? baslangic = null, DateOnly? bitis = null, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<KazancOzetiDto> KazancAsync(int aySayisi = 12, CancellationToken ct = default) => throw new NotImplementedException();
}
