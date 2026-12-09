using System.Globalization;
using Emlak.Api.Data;
using Emlak.Api.Models;
using Emlak.Api.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Api.Endpoints;

/// <summary>Herkese açık (kimlik doğrulamasız) uçlar. Sayfa kendisi Pages/Ilan.cshtml'dir.</summary>
public static class GenelEndpoints
{
    public const string CerezAdi = "ziyaretci";

    public static string ZiyaretciKodu(HttpContext http)
    {
        if (http.Request.Cookies.TryGetValue(CerezAdi, out var v) && Guid.TryParse(v, out _)) return v;
        var yeni = Guid.NewGuid().ToString("N");
        http.Response.Cookies.Append(CerezAdi, yeni, new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = http.Request.IsHttps, MaxAge = TimeSpan.FromDays(365), IsEssential = true
        });
        return yeni;
    }

    public static void MapGenel(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/i/{kod}").AllowAnonymous();

        g.MapGet("/slotlar", async (string kod, string? tarih, EmlakDbContext db, TimeProvider zaman) =>
        {
            if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
                return Yardimcilar.Hata(400, "Tarih 'yyyy-MM-dd' biçiminde olmalı.");
            var simdi = zaman.GetUtcNow().UtcDateTime;
            var bugun = Zaman.YerelTarih(simdi);
            if (t < bugun || t > bugun.AddDays(SlotServisi.MaksimumGunIleri))
                return Yardimcilar.Hata(400, $"Tarih bugün ile {SlotServisi.MaksimumGunIleri} gün sonrası arasında olmalı.");
            if (!await db.Ilanlar.AnyAsync(i => i.HerkeseAcikKod == kod && i.Durum == IlanDurumu.Aktif)) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            var slotlar = await BosSlotlarAsync(db, t, simdi);
            return Results.Ok(slotlar.Select(s => new SlotDto(s, Zaman.YerelDen(s).ToString("HH:mm", CultureInfo.InvariantCulture))));
        });

        g.MapPost("/favori", async (string kod, HttpContext http, EmlakDbContext db) =>
        {
            var ilan = await db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.HerkeseAcikKod == kod && i.Durum != IlanDurumu.Pasif);
            if (ilan is null) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            var z = ZiyaretciKodu(http);
            var mevcut = await db.Favoriler.FirstOrDefaultAsync(f => f.IlanId == ilan.Id && f.ZiyaretciKodu == z);
            bool favori;
            if (mevcut is not null) { db.Favoriler.Remove(mevcut); favori = false; }
            else { db.Favoriler.Add(new Favori { IlanId = ilan.Id, ZiyaretciKodu = z }); favori = true; }
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { favori = true; } // eşzamanlı ekleme: zaten favoride
            return Results.Ok(new { favori, sayi = await db.Favoriler.CountAsync(f => f.IlanId == ilan.Id) });
        }).RequireRateLimiting("favori");

        g.MapPost("/randevu", async (string kod, RandevuTalepDto d, EmlakDbContext db, TimeProvider zaman) =>
        {
            var ilan = await db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.HerkeseAcikKod == kod);
            if (ilan is null || ilan.Durum == IlanDurumu.Pasif) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            if (ilan.Durum != IlanDurumu.Aktif) return Yardimcilar.Hata(400, "Bu ilan için artık randevu alınamıyor.");

            var simdi = zaman.GetUtcNow().UtcDateTime;
            var bas = Zaman.UtcDuzelt(d.Baslangic);
            var yerelTarih = Zaman.YerelTarih(bas);
            // Geçerli (çalışma saati içinde, hizalı, gelecekte) bir slot mu?
            var saatler = await db.MusaitSaatler.AsNoTracking().ToListAsync();
            var gecerli = SlotServisi.BosSlotlar(yerelTarih, saatler, Array.Empty<(DateTime, DateTime)>(), simdi);
            if (!gecerli.Contains(bas) || yerelTarih > Zaman.YerelTarih(simdi).AddDays(SlotServisi.MaksimumGunIleri))
                return Yardimcilar.Hata(400, "Seçilen saat geçerli bir randevu saati değil.");

            var r = new Randevu
            {
                IlanId = ilan.Id, TalepEdenAd = d.Ad.Trim(), TalepEdenTelefon = d.Telefon.Trim(),
                Baslangic = bas, Bitis = bas + SlotServisi.SlotSuresi, Durum = RandevuDurumu.Bekliyor
            };
            db.Randevular.Add(r);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException e) when (Yardimcilar.CakismaMi(e))
            { return Yardimcilar.Hata(409, "Seçtiğiniz saat az önce başka biri tarafından alındı. Lütfen başka bir saat seçin."); }
            return Results.Ok(new { mesaj = "Randevu talebiniz alındı. Onaylandığında sizinle iletişime geçilecektir.", id = r.Id });
        }).Dogrula().RequireRateLimiting("randevu");
    }

    public static async Task<List<DateTime>> BosSlotlarAsync(EmlakDbContext db, DateOnly tarih, DateTime simdi)
    {
        var saatler = await db.MusaitSaatler.AsNoTracking().ToListAsync();
        var bas = Zaman.UtcYap(tarih, TimeOnly.MinValue);
        var bit = bas.AddDays(1);
        var mesgul = await db.Randevular.AsNoTracking()
            .Where(r => (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi) && r.Baslangic < bit && r.Bitis > bas)
            .Select(r => new { r.Baslangic, r.Bitis }).ToListAsync();
        return SlotServisi.BosSlotlar(tarih, saatler, mesgul.Select(m => (m.Baslangic, m.Bitis)), simdi);
    }
}
