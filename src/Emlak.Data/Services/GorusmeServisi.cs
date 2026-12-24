using Emlak.Data.Models;
using Emlak.Shared;

namespace Emlak.Data.Services;

public class GorusmeServisi : IGorusmeServisi
{
    private readonly EmlakDbContext _db;
    private readonly TimeProvider _zaman;

    public GorusmeServisi(EmlakDbContext db, TimeProvider zaman) { _db = db; _zaman = zaman; }

    public Task<List<Gorusme>> ListeleAsync(int musteriId, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<Gorusme> EkleAsync(int musteriId, GorusmeKaydetDto dto, CancellationToken ct = default) => throw new NotImplementedException();
    public Task SilAsync(int id, CancellationToken ct = default) => throw new NotImplementedException();
    public Task<List<Gorusme>> BekleyenAramalarAsync(CancellationToken ct = default) => throw new NotImplementedException();
    public Task HatirlatmaTamamlaAsync(int id, CancellationToken ct = default) => throw new NotImplementedException();
}
