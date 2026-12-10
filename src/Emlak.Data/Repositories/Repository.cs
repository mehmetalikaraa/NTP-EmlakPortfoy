using System.Linq.Expressions;
using Emlak.Data.Models;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Repositories;

/// <summary>EF Core üzerinde generic repository. Yazma işlemleri hemen kaydedilir.</summary>
public class Repository<T> : IRepository<T> where T : BaseEntity
{
    protected readonly EmlakDbContext Db;
    protected DbSet<T> Set => Db.Set<T>();

    public Repository(EmlakDbContext db) { Db = db ?? throw new ArgumentNullException(nameof(db)); }

    public virtual async Task<T?> GetirAsync(int id, CancellationToken ct = default) => await Set.FindAsync(new object[] { id }, ct);

    protected virtual IQueryable<T> Sorgu(Expression<Func<T, bool>>? filtre, bool izle = false)
    {
        IQueryable<T> s = izle ? Set : Set.AsNoTracking();
        return filtre is null ? s : s.Where(filtre);
    }

    public virtual Task<List<T>> ListeleAsync(Expression<Func<T, bool>>? filtre = null, CancellationToken ct = default) =>
        Sorgu(filtre).OrderBy(x => x.Id).ToListAsync(ct);

    public virtual async Task<SayfaliSonuc<T>> SayfaliListeleAsync(Expression<Func<T, bool>>? filtre, int sayfa, int sayfaBoyutu, CancellationToken ct = default)
    {
        (sayfa, sayfaBoyutu) = SayfaDuzelt(sayfa, sayfaBoyutu);
        var s = Sorgu(filtre);
        var toplam = await s.CountAsync(ct);
        var liste = await s.OrderBy(x => x.Id).Skip((sayfa - 1) * sayfaBoyutu).Take(sayfaBoyutu).ToListAsync(ct);
        return new SayfaliSonuc<T>(liste, toplam, sayfa, sayfaBoyutu);
    }

    protected static (int Sayfa, int Boyut) SayfaDuzelt(int sayfa, int boyut) => (Math.Max(sayfa, 1), Math.Clamp(boyut, 1, 100));

    public virtual Task<int> SayAsync(Expression<Func<T, bool>>? filtre = null, CancellationToken ct = default) => Sorgu(filtre).CountAsync(ct);
    public virtual Task<bool> VarMiAsync(Expression<Func<T, bool>> filtre, CancellationToken ct = default) => Set.AnyAsync(filtre, ct);

    public virtual async Task EkleAsync(T varlik, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(varlik);
        Set.Add(varlik);
        await Db.SaveChangesAsync(ct);
    }

    public virtual async Task GuncelleAsync(T varlik, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(varlik);
        if (Db.Entry(varlik).State == EntityState.Detached) Set.Update(varlik);
        await Db.SaveChangesAsync(ct);
    }

    public virtual async Task SilAsync(T varlik, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(varlik);
        Set.Remove(varlik);
        await Db.SaveChangesAsync(ct);
    }
}
