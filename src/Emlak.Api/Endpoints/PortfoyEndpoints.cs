using Emlak.Api.Data;
using Emlak.Api.Models;
using Emlak.Api.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Api.Endpoints;

public static class PortfoyEndpoints
{
    public static void MapPortfoyler(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/portfoyler");

        g.MapPost("", async (PortfoyOlusturDto d, HttpContext http, EmlakDbContext db, PortfoyPdfServisi pdf, TimeProvider zaman, IConfiguration cfg) =>
        {
            var musteri = await db.Musteriler.FindAsync(d.MusteriId);
            if (musteri is null) return Yardimcilar.Hata(404, "Müşteri bulunamadı.");
            var idler = d.IlanIdleri.Distinct().ToList();
            var ilanlar = await db.Ilanlar.Include(i => i.Fotograflar).Where(i => idler.Contains(i.Id)).ToListAsync();
            if (ilanlar.Count != idler.Count) return Yardimcilar.Hata(400, "Seçilen ilanlardan bazıları bulunamadı.");
            var sirali = idler.Select(id => ilanlar.First(i => i.Id == id)).ToList();

            var simdi = zaman.GetUtcNow().UtcDateTime;
            var emlakci = http.User.Identity?.Name ?? "Emlak Danışmanı";
            var genelUrl = GenelUrl(http, cfg);
            var bytes = pdf.Uret(musteri, emlakci, sirali, genelUrl, simdi);

            var ad = $"portfoy-m{musteri.Id}-{Zaman.YerelDen(simdi):yyyyMMdd-HHmmss}.pdf";
            var kayit = new Portfoy { MusteriId = musteri.Id, OlusturmaTarihi = simdi, PdfAdi = ad };
            kayit.Ilanlar.AddRange(idler.Select(id => new PortfoyIlani { IlanId = id }));
            db.Portfoyler.Add(kayit);
            await db.SaveChangesAsync();
            http.Response.Headers["X-Portfoy-Id"] = kayit.Id.ToString();
            return Results.File(bytes, "application/pdf", ad);
        }).Dogrula();

        g.MapGet("", async (EmlakDbContext db) =>
        {
            var liste = await db.Portfoyler.AsNoTracking().Include(p => p.Musteri).Include(p => p.Ilanlar)
                .OrderByDescending(p => p.OlusturmaTarihi).ToListAsync();
            return Results.Ok(liste.Select(p => new PortfoyGecmisDto(p.Id, p.MusteriId, p.Musteri?.AdSoyad, p.OlusturmaTarihi, p.PdfAdi, p.Ilanlar.Select(i => i.IlanId).ToList())));
        });
    }

    /// <summary>Herkese açık sayfa adresi: Uygulama:GenelUrl ayarı, yoksa isteğin kendi adresi.</summary>
    public static string GenelUrl(HttpContext http, IConfiguration cfg)
    {
        var ayar = cfg["Uygulama:GenelUrl"];
        return !string.IsNullOrWhiteSpace(ayar) ? ayar.TrimEnd('/') : $"{http.Request.Scheme}://{http.Request.Host}";
    }
}
