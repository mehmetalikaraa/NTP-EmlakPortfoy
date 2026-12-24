using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Services;

/// <summary>Panel (ana sayfa) istatistikleri.</summary>
public class PanelServisi : IPanelServisi
{
    private readonly EmlakDbContext _db;
    private readonly IRandevuRepository _randevular;
    private readonly TimeProvider _zaman;

    public PanelServisi(EmlakDbContext db, IRandevuRepository randevular, TimeProvider zaman) { _db = db; _randevular = randevular; _zaman = zaman; }

    public async Task<PanelDto> GetirAsync(CancellationToken ct = default)
    {
        var simdi = _zaman.GetUtcNow().UtcDateTime;
        var bugun = Zaman.YerelTarih(simdi);
        var gunBas = Zaman.UtcYap(bugun, TimeOnly.MinValue);

        // Panel oturum açmış emlakçıya özeldir: kendi ilanları, kendi randevuları ve müşterileri.
        var ben = _db.AktifEmlakciId;
        var ilanlarim = _db.Ilanlar.AsNoTracking().Where(i => ben == null || i.EmlakciId == ben);
        var bugunku = (await _randevular.AktifRandevularAsync(gunBas, gunBas.AddDays(1), ct)).Select(r => r.ToDto()).ToList();

        var ilgi = await ilanlarim.Where(i => i.Durum == IlanDurumu.Aktif)
            .Select(i => new IlanIlgiDto(i.Id, i.Baslik, i.GoruntulenmeSayisi, _db.Favoriler.Count(f => f.IlanId == i.Id)))
            .ToListAsync(ct);

        var ilk = Zaman.UtcYap(bugun.AddDays(-13), TimeOnly.MinValue);
        var tarihler = await _db.Goruntulenmeler.AsNoTracking().Where(g => g.Tarih >= ilk && ilanlarim.Any(i => i.Id == g.IlanId)).Select(g => g.Tarih).ToListAsync(ct);
        var gruplu = tarihler.GroupBy(Zaman.YerelTarih).ToDictionary(g => g.Key, g => g.Count());
        var grafik = Enumerable.Range(0, 14).Select(n => bugun.AddDays(-13 + n))
            .Select(t => new GunlukGoruntulenmeDto(t, gruplu.GetValueOrDefault(t))).ToList();

        return new PanelDto(
            bugunku,
            await _randevular.SayAsync(r => r.Durum == RandevuDurumu.Bekliyor && r.Bitis > simdi, ct),
            await ilanlarim.CountAsync(i => i.Durum == IlanDurumu.Aktif, ct),
            await _db.Musteriler.CountAsync(ct),
            ilgi.OrderByDescending(x => x.Goruntulenme).ToList(),
            ilgi.OrderByDescending(x => x.Goruntulenme + x.Favori * 3).ThenByDescending(x => x.Favori).Take(5).ToList(),
            grafik);
    }
}
