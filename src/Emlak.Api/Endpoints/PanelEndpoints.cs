using Emlak.Api.Data;
using Emlak.Api.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Api.Endpoints;

public static class PanelEndpoints
{
    public static void MapPanel(this RouteGroupBuilder api)
    {
        api.MapGet("/panel", async (EmlakDbContext db, TimeProvider zaman) =>
        {
            var simdi = zaman.GetUtcNow().UtcDateTime;
            var bugun = Zaman.YerelTarih(simdi);
            var gunBas = Zaman.UtcYap(bugun, TimeOnly.MinValue);
            var gunBit = gunBas.AddDays(1);

            var bugunku = (await db.Randevular.AsNoTracking().Include(r => r.Ilan)
                .Where(r => r.Baslangic >= gunBas && r.Baslangic < gunBit && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi))
                .OrderBy(r => r.Baslangic).ToListAsync()).Select(r => r.ToDto()).ToList();

            var ilgi = await db.Ilanlar.AsNoTracking().Where(i => i.Durum == IlanDurumu.Aktif)
                .Select(i => new IlanIlgiDto(i.Id, i.Baslik, i.GoruntulenmeSayisi, db.Favoriler.Count(f => f.IlanId == i.Id)))
                .ToListAsync();

            var ilk = Zaman.UtcYap(bugun.AddDays(-13), TimeOnly.MinValue);
            var tarihler = await db.Goruntulenmeler.AsNoTracking().Where(g => g.Tarih >= ilk).Select(g => g.Tarih).ToListAsync();
            var gruplu = tarihler.GroupBy(Zaman.YerelTarih).ToDictionary(g => g.Key, g => g.Count());
            var grafik = Enumerable.Range(0, 14).Select(n => bugun.AddDays(-13 + n))
                .Select(t => new GunlukGoruntulenmeDto(t, gruplu.GetValueOrDefault(t))).ToList();

            return Results.Ok(new PanelDto(
                bugunku,
                await db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor),
                await db.Ilanlar.CountAsync(i => i.Durum == IlanDurumu.Aktif),
                await db.Musteriler.CountAsync(),
                ilgi.OrderByDescending(x => x.Goruntulenme).ToList(),
                ilgi.OrderByDescending(x => x.Goruntulenme + x.Favori * 3).ThenByDescending(x => x.Favori).Take(5).ToList(),
                grafik));
        });
    }
}
