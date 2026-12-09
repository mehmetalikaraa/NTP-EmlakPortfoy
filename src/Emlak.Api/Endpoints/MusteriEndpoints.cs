using Emlak.Api.Data;
using Emlak.Api.Models;
using Emlak.Api.Services;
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
        g.MapPost("", async (MusteriDto d, EmlakDbContext db) =>
        {
            var m = new Musteri(); m.Uygula(d);
            db.Musteriler.Add(m); await db.SaveChangesAsync();
            return Results.Created($"/api/musteriler/{m.Id}", m.ToDto());
        }).Dogrula();
        g.MapPut("/{id:int}", async (int id, MusteriDto d, EmlakDbContext db) =>
        {
            var m = await db.Musteriler.FindAsync(id);
            if (m is null) return Yardimcilar.Hata(404, "Müşteri bulunamadı.");
            m.Uygula(d); await db.SaveChangesAsync();
            return Results.Ok(m.ToDto());
        }).Dogrula();
        g.MapDelete("/{id:int}", async (int id, EmlakDbContext db) =>
        {
            var m = await db.Musteriler.FindAsync(id);
            if (m is null) return Yardimcilar.Hata(404, "Müşteri bulunamadı.");
            db.Musteriler.Remove(m); await db.SaveChangesAsync();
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
        e.MapPost("", async (EvSahibiDto d, EmlakDbContext db) =>
        {
            var x = new EvSahibi { AdSoyad = d.AdSoyad.Trim(), Telefon = d.Telefon, Email = d.Email, Not = d.Not };
            db.EvSahipleri.Add(x); await db.SaveChangesAsync();
            return Results.Created($"/api/ev-sahipleri/{x.Id}", ESDto(x));
        }).Dogrula();
        e.MapPut("/{id:int}", async (int id, EvSahibiDto d, EmlakDbContext db) =>
        {
            var x = await db.EvSahipleri.FindAsync(id);
            if (x is null) return Yardimcilar.Hata(404, "Ev sahibi bulunamadı.");
            x.AdSoyad = d.AdSoyad.Trim(); x.Telefon = d.Telefon; x.Email = d.Email; x.Not = d.Not;
            await db.SaveChangesAsync();
            return Results.Ok(ESDto(x));
        }).Dogrula();
        e.MapDelete("/{id:int}", async (int id, EmlakDbContext db) =>
        {
            var x = await db.EvSahipleri.FindAsync(id);
            if (x is null) return Yardimcilar.Hata(404, "Ev sahibi bulunamadı.");
            db.EvSahipleri.Remove(x); await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    private static EvSahibiDto ESDto(EvSahibi x) => new() { Id = x.Id, AdSoyad = x.AdSoyad, Telefon = x.Telefon, Email = x.Email, Not = x.Not };
}
