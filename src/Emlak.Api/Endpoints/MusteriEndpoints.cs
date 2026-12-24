using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Api.Endpoints;

public static class MusteriEndpoints
{
    public static void MapMusteriler(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/musteriler");
        g.MapGet("", async (EmlakDbContext db, string? q) =>
        {
            var s = db.Musteriler.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(q)) s = s.Where(m => EF.Functions.ILike(m.AdSoyad, "%" + q.Trim().Replace("%", "\\%").Replace("_", "\\_") + "%"));
            return Results.Ok((await s.OrderBy(m => m.AdSoyad).ToListAsync()).Select(m => m.ToDto()));
        });
        g.MapGet("/{id:int}", async (int id, EmlakDbContext db) =>
            await db.Musteriler.FindAsync(id) is { } m ? Results.Ok(m.ToDto()) : Yardimcilar.Hata(404, "Müşteri bulunamadı."));
        // Kayıt kuralları masaüstüyle ortaktır (IMusteriServisi, IEvSahibiServisi).
        g.MapPost("", async (MusteriDto d, IMusteriServisi musteriler, CancellationToken ct) =>
        {
            var m = await musteriler.OlusturAsync(d, ct);
            return Results.Created($"/api/musteriler/{m.Id}", m.ToDto());
        }).Dogrula();
        g.MapPut("/{id:int}", async (int id, MusteriDto d, IMusteriServisi musteriler, CancellationToken ct) =>
            Results.Ok((await musteriler.GuncelleAsync(id, d, ct)).ToDto())).Dogrula();
        g.MapDelete("/{id:int}", async (int id, IMusteriServisi musteriler, CancellationToken ct) =>
        {
            await musteriler.SilAsync(id, ct);
            return Results.NoContent();
        });
        g.MapGet("/{id:int}/eslesen-ilanlar", async (int id, EmlakDbContext db, EslestirmeServisi es, int? minUyum) =>
        {
            var m = await db.Musteriler.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (m is null) return Yardimcilar.Hata(404, "Müşteri bulunamadı.");
            var esik = minUyum ?? EslestirmeServisi.VarsayilanEsik;
            var adaylar = await db.Ilanlar.AsNoTracking().Include(i => i.Fotograflar).Where(i => i.Durum == IlanDurumu.Aktif)
                .Where(i => m.ArananTur == null || i.Tur == m.ArananTur).ToListAsync();
            var sonuc = adaylar.Select(i => new EslesenIlanDto(i.ToDto(), es.Puanla(m, i)))
                .Where(x => x.Uyum >= esik && x.Uyum > 0).OrderByDescending(x => x.Uyum).ThenBy(x => x.Ilan.Fiyat).ToList();
            return Results.Ok(sonuc);
        });

        var e = api.MapGroup("/ev-sahipleri");
        e.MapGet("", async (EmlakDbContext db) => Results.Ok(await db.EvSahipleri.AsNoTracking().OrderBy(x => x.AdSoyad).Select(x => ESDto(x)).ToListAsync()));
        e.MapGet("/{id:int}", async (int id, EmlakDbContext db) =>
            await db.EvSahipleri.FindAsync(id) is { } x ? Results.Ok(ESDto(x)) : Yardimcilar.Hata(404, "Ev sahibi bulunamadı."));
        e.MapPost("", async (EvSahibiDto d, IEvSahibiServisi sahipler, CancellationToken ct) =>
        {
            var x = await sahipler.OlusturAsync(d, ct);
            return Results.Created($"/api/ev-sahipleri/{x.Id}", ESDto(x));
        }).Dogrula();
        e.MapPut("/{id:int}", async (int id, EvSahibiDto d, IEvSahibiServisi sahipler, CancellationToken ct) =>
            Results.Ok(ESDto(await sahipler.GuncelleAsync(id, d, ct)))).Dogrula();
        e.MapDelete("/{id:int}", async (int id, IEvSahibiServisi sahipler, CancellationToken ct) =>
        {
            await sahipler.SilAsync(id, ct);
            return Results.NoContent();
        });
    }

    private static EvSahibiDto ESDto(EvSahibi x) => new() { Id = x.Id, AdSoyad = x.AdSoyad, Telefon = x.Telefon, Email = x.Email, Not = x.Not };
}
