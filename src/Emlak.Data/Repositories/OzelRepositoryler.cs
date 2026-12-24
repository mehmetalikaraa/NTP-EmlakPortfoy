using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Emlak.Data.Repositories;

public class IlanRepository : Repository<Ilan>, IIlanRepository
{
    public IlanRepository(EmlakDbContext db) : base(db) { }

    private static string KacisLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    public async Task<SayfaliSonuc<Ilan>> AraAsync(IlanFiltre f, int sayfa, int sayfaBoyutu, CancellationToken ct = default)
    {
        (sayfa, sayfaBoyutu) = SayfaDuzelt(sayfa, sayfaBoyutu);
        var s = Db.Ilanlar.AsNoTracking().AsQueryable();
        if (f.Durum is { } d) s = s.Where(i => i.Durum == d);
        if (f.Tur is { } t) s = s.Where(i => i.Tur == t);
        if (f.Tip is { } tp) s = s.Where(i => i.Tip == tp);
        if (!string.IsNullOrWhiteSpace(f.Il)) { var il = f.Il.Trim(); s = s.Where(i => EF.Functions.ILike(i.Il, il)); }
        if (!string.IsNullOrWhiteSpace(f.Ilce)) { var ilce = f.Ilce.Trim(); s = s.Where(i => EF.Functions.ILike(i.Ilce, ilce)); }
        if (f.MinFiyat is { } mn) s = s.Where(i => i.Fiyat >= mn);
        if (f.MaxFiyat is { } mx) s = s.Where(i => i.Fiyat <= mx);
        if (!string.IsNullOrWhiteSpace(f.Metin)) { var kalip = "%" + KacisLike(f.Metin.Trim()) + "%"; s = s.Where(i => EF.Functions.ILike(i.Baslik, kalip)); }
        if (f.EmlakciId is { } e) s = s.Where(i => i.EmlakciId == e);
        var toplam = await s.CountAsync(ct);
        var liste = await s.Include(i => i.Fotograflar).Include(i => i.Emlakci).OrderByDescending(i => i.OlusturmaTarihi).ThenByDescending(i => i.Id)
            .Skip((sayfa - 1) * sayfaBoyutu).Take(sayfaBoyutu).ToListAsync(ct);
        return new SayfaliSonuc<Ilan>(liste, toplam, sayfa, sayfaBoyutu);
    }

    public Task<Ilan?> DetayliGetirAsync(int id, bool izle = false, CancellationToken ct = default)
    {
        IQueryable<Ilan> s = Db.Ilanlar.Include(i => i.Fotograflar).Include(i => i.Emlakci);
        if (!izle) s = s.AsNoTracking();
        return s.FirstOrDefaultAsync(i => i.Id == id, ct);
    }

    public Task<Ilan?> KodlaGetirAsync(string kod, CancellationToken ct = default) =>
        Db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.HerkeseAcikKod == kod, ct);

    public Task<List<Ilan>> AktifIlanlarAsync(IlanTuru? tur, CancellationToken ct = default) =>
        Db.Ilanlar.AsNoTracking().Include(i => i.Fotograflar).Include(i => i.Emlakci).Where(i => i.Durum == IlanDurumu.Aktif)
            .Where(i => tur == null || i.Tur == tur).ToListAsync(ct);

    public Task<List<Ilan>> DetayliListeleAsync(IReadOnlyCollection<int> idler, CancellationToken ct = default) =>
        Db.Ilanlar.Include(i => i.Fotograflar).Include(i => i.Emlakci).Where(i => idler.Contains(i.Id)).ToListAsync(ct);

    public async Task KodlaEkleAsync(Ilan ilan, CancellationToken ct = default)
    {
        for (int deneme = 0; ; deneme++)
        {
            ilan.HerkeseAcikKod = IlanKodUretici.Uret();
            Db.Ilanlar.Add(ilan);
            try { await Db.SaveChangesAsync(ct); return; }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" } && deneme < 5)
            { Db.Entry(ilan).State = EntityState.Detached; } // kod çakıştı, yeniden dene
        }
    }
}

public class MusteriRepository : Repository<Musteri>, IMusteriRepository
{
    public MusteriRepository(EmlakDbContext db) : base(db) { }

    public async Task<List<Musteri>> AraAsync(string? ad, CancellationToken ct = default)
    {
        var s = Db.Musteriler.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(ad))
        {
            var kalip = "%" + ad.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            s = s.Where(m => EF.Functions.ILike(m.AdSoyad, kalip));
        }
        return await s.OrderBy(m => m.AdSoyad).ToListAsync(ct);
    }
}

public class EvSahibiRepository : Repository<EvSahibi>, IEvSahibiRepository
{
    public EvSahibiRepository(EmlakDbContext db) : base(db) { }
    public override Task<List<EvSahibi>> ListeleAsync(System.Linq.Expressions.Expression<Func<EvSahibi, bool>>? filtre = null, CancellationToken ct = default) =>
        Sorgu(filtre).OrderBy(x => x.AdSoyad).ToListAsync(ct);
}

public class RandevuRepository : Repository<Randevu>, IRandevuRepository
{
    public RandevuRepository(EmlakDbContext db) : base(db) { }

    public Task<Randevu?> DetayliGetirAsync(int id, CancellationToken ct = default) =>
        Db.Randevular.Include(r => r.Ilan).FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<List<Randevu>> FiltreliListeleAsync(RandevuDurumu? durum, DateTime? bas, DateTime? bit, CancellationToken ct = default)
    {
        var s = Db.Randevular.AsNoTracking().Include(r => r.Ilan).AsQueryable();
        if (durum is { } d) s = s.Where(r => r.Durum == d);
        if (bas is { } b && bit is { } e) s = s.Where(r => r.Baslangic >= b && r.Baslangic < e);
        return s.OrderBy(r => r.Baslangic).ToListAsync(ct);
    }

    public Task<bool> CakisanVarMiAsync(int? emlakciId, DateTime basUtc, DateTime bitUtc, int? haricId = null, CancellationToken ct = default) =>
        Db.Randevular.IgnoreQueryFilters().AnyAsync(r => r.EmlakciId == emlakciId && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi)
            && r.Baslangic < bitUtc && r.Bitis > basUtc && (haricId == null || r.Id != haricId), ct);

    public async Task<List<(DateTime Bas, DateTime Bit)>> MesgulAraliklarAsync(int? emlakciId, DateTime basUtc, DateTime bitUtc, CancellationToken ct = default)
    {
        var l = await Db.Randevular.AsNoTracking().IgnoreQueryFilters()
            .Where(r => r.EmlakciId == emlakciId && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi) && r.Baslangic < bitUtc && r.Bitis > basUtc)
            .Select(r => new { r.Baslangic, r.Bitis }).ToListAsync(ct);
        return l.Select(x => (x.Baslangic, x.Bitis)).ToList();
    }

    public Task<List<Randevu>> IlaninAcikRandevulariAsync(int ilanId, DateTime simdiUtc, CancellationToken ct = default) =>
        Db.Randevular.Where(r => r.IlanId == ilanId && r.Bitis > simdiUtc && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi)).ToListAsync(ct);

    public Task<List<Randevu>> AktifRandevularAsync(DateTime basUtc, DateTime bitUtc, CancellationToken ct = default) =>
        Db.Randevular.AsNoTracking().Include(r => r.Ilan)
            .Where(r => r.Baslangic >= basUtc && r.Baslangic < bitUtc && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi))
            .OrderBy(r => r.Baslangic).ToListAsync(ct);
}

public class PortfoyRepository : Repository<Portfoy>, IPortfoyRepository
{
    public PortfoyRepository(EmlakDbContext db) : base(db) { }

    public Task<List<Portfoy>> GecmisAsync(CancellationToken ct = default) =>
        Db.Portfoyler.AsNoTracking().Include(p => p.Musteri).Include(p => p.Ilanlar).OrderByDescending(p => p.OlusturmaTarihi).ToListAsync(ct);
}
