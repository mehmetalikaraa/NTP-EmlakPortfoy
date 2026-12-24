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

        g.MapPost("", async (RandevuEkleDto d, EmlakDbContext db) =>
        {
            var ilan = await db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.Id == d.IlanId);
            if (ilan is null) return Yardimcilar.Hata(400, "İlan bulunamadı.");
            if (ilan.EmlakciId != db.AktifEmlakciId)
                return Yardimcilar.Hata(403, "Bu ilan başka bir emlakçıya ait; randevu için ilan sahibiyle iletişime geçin.");
            if (d.MusteriId is not null && !await db.Musteriler.AnyAsync(m => m.Id == d.MusteriId)) return Yardimcilar.Hata(400, "Müşteri bulunamadı.");
            var bas = Zaman.UtcDuzelt(d.Baslangic);
            var bit = Zaman.UtcDuzelt(d.Bitis ?? bas + SlotServisi.SlotSuresi);
            if (bit <= bas) return Yardimcilar.Hata(400, "Bitiş, başlangıçtan sonra olmalı.");
            var r = new Randevu
            {
                EmlakciId = ilan.EmlakciId, IlanId = d.IlanId, MusteriId = d.MusteriId, TalepEdenAd = d.TalepEdenAd.Trim(), TalepEdenTelefon = d.TalepEdenTelefon.Trim(),
                Baslangic = bas, Bitis = bit, Durum = RandevuDurumu.Onaylandi, Not = d.Not
            };
            db.Randevular.Add(r);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException e) when (Yardimcilar.CakismaMi(e))
            { return Yardimcilar.Hata(409, "Bu saat aralığında başka bir randevu var."); }
            return Results.Created($"/api/randevular/{r.Id}", r.ToDto());
        }).Dogrula();

        g.MapPatch("/{id:int}/onayla", (int id, EmlakDbContext db) => DurumDegistir(db, id, RandevuDurumu.Onaylandi, RandevuDurumu.Bekliyor));
        g.MapPatch("/{id:int}/reddet", (int id, EmlakDbContext db) => DurumDegistir(db, id, RandevuDurumu.Reddedildi, RandevuDurumu.Bekliyor));
        g.MapPatch("/{id:int}/reddedir", (int id, EmlakDbContext db) => DurumDegistir(db, id, RandevuDurumu.Reddedildi, RandevuDurumu.Bekliyor)); // spec'teki yazım
        g.MapPatch("/{id:int}/iptal", (int id, EmlakDbContext db) => DurumDegistir(db, id, RandevuDurumu.Iptal, RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi));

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

    private static async Task<IResult> DurumDegistir(EmlakDbContext db, int id, RandevuDurumu yeni, params RandevuDurumu[] izinliOnceki)
    {
        var r = await db.Randevular.Include(x => x.Ilan).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null) return Yardimcilar.Hata(404, "Randevu bulunamadı.");
        if (!izinliOnceki.Contains(r.Durum)) return Yardimcilar.Hata(409, "Randevunun mevcut durumu bu işleme izin vermiyor.");
        r.Durum = yeni;
        await db.SaveChangesAsync();
        return Results.Ok(r.ToDto());
    }
}
