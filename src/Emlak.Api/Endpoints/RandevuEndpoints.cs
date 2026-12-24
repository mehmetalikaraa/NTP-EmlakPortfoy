using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Api.Endpoints;

public static class RandevuEndpoints
{
    public static void MapRandevular(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/randevular");

        g.MapGet("", async (EmlakDbContext db, string? durum, string? tarih) =>
        {
            if (!Yardimcilar.EnumCoz(durum, out RandevuDurumu? dr)) return Yardimcilar.Hata(400, "durum değeri geçersiz.");
            var s = db.Randevular.AsNoTracking().Include(r => r.Ilan).AsQueryable();
            if (dr is not null) s = s.Where(r => r.Durum == dr);
            if (!string.IsNullOrEmpty(tarih))
            {
                if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", out var t)) return Yardimcilar.Hata(400, "Tarih 'yyyy-MM-dd' biçiminde olmalı.");
                var bas = Zaman.UtcYap(t, TimeOnly.MinValue);
                var bit = bas.AddDays(1);
                s = s.Where(r => r.Baslangic >= bas && r.Baslangic < bit);
            }
            return Results.Ok((await s.OrderBy(r => r.Baslangic).ToListAsync()).Select(r => r.ToDto()));
        });

        // Kurallar masaüstüyle ortaktır (IRandevuServisi); hatalar Program.cs'te HTTP koduna çevrilir.
        g.MapPost("", async (RandevuEkleDto d, IRandevuServisi randevular, CancellationToken ct) =>
        {
            var r = await randevular.ElleEkleAsync(d, ct);
            return Results.Created($"/api/randevular/{r.Id}", r.ToDto());
        }).Dogrula();

        g.MapPatch("/{id:int}/onayla", async (int id, IRandevuServisi r, CancellationToken ct) => Results.Ok((await r.OnaylaAsync(id, ct)).ToDto()));
        g.MapPatch("/{id:int}/reddet", async (int id, IRandevuServisi r, CancellationToken ct) => Results.Ok((await r.ReddetAsync(id, ct)).ToDto()));
        g.MapPatch("/{id:int}/reddedir", async (int id, IRandevuServisi r, CancellationToken ct) => Results.Ok((await r.ReddetAsync(id, ct)).ToDto())); // spec'teki yazım
        g.MapPatch("/{id:int}/iptal", async (int id, IRandevuServisi r, CancellationToken ct) => Results.Ok((await r.IptalAsync(id, ct)).ToDto()));

        g.MapPost("/{id:int}/musteri", async (int id, IRandevuServisi randevular, CancellationToken ct) =>
        {
            var s = await randevular.MusteriyeCevirAsync(id, ct);
            return Results.Ok(new MusteriyeCevirDto(s.Musteri.ToDto(), s.Yeni));
        });

        api.MapGet("/musait-saatler", async (EmlakDbContext db) =>
            Results.Ok(await db.MusaitSaatler.AsNoTracking().OrderBy(s => s.GunHaftasi).ThenBy(s => s.Baslangic)
                .Select(s => new MusaitSaatDto(s.GunHaftasi, s.Baslangic, s.Bitis)).ToListAsync()));

        api.MapPut("/musait-saatler", async (List<MusaitSaatDto> liste, EmlakDbContext db) =>
        {
            foreach (var s in liste)
                if (s.GunHaftasi is < 0 or > 6 || s.Bitis <= s.Baslangic)
                    return Yardimcilar.Hata(400, "Gün 0-6 arasında olmalı ve bitiş saati başlangıçtan sonra olmalı.");
            foreach (var gun in liste.GroupBy(s => s.GunHaftasi))
            {
                var sirali = gun.OrderBy(s => s.Baslangic).ToList();
                for (int i = 1; i < sirali.Count; i++)
                    if (sirali[i].Baslangic < sirali[i - 1].Bitis) return Yardimcilar.Hata(400, "Aynı gün içindeki çalışma aralıkları çakışamaz.");
            }
            await using var tx = await db.Database.BeginTransactionAsync();
            db.MusaitSaatler.RemoveRange(db.MusaitSaatler);
            db.MusaitSaatler.AddRange(liste.Select(s => new MusaitSaat { EmlakciId = db.AktifEmlakciId, GunHaftasi = s.GunHaftasi, Baslangic = s.Baslangic, Bitis = s.Bitis }));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.Ok(liste);
        });
    }
}
