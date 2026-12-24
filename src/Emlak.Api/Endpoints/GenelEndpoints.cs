using System.Globalization;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Api.Endpoints;

/// <summary>Herkese açık (kimlik doğrulamasız) uçlar. Sayfa kendisi Pages/Ilan.cshtml'dir.</summary>
public static class GenelEndpoints
{
    public const string CerezAdi = "ziyaretci";
    public const string RandevuOnayMesaji = "Talebiniz alındı, emlak danışmanı onaylayınca size dönecek.";
    public const int MaksBekleyenTalep = 3;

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
        // Favorilerim görünümü: tarayıcıdaki kodlardan yalnızca aktif ilanların herkese açık özetini döner.
        app.MapGet("/favorilerim/liste", async (string? kodlar, IVitrinServisi vitrin) =>
        {
            var liste = (kodlar ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(k => k.Length is > 0 and <= 20 && k.All(char.IsAsciiLetterOrDigit)).Distinct().Take(100).ToList();
            var ogeler = liste.Count == 0 ? new List<VitrinIlanOzeti>() : await vitrin.KodlarlaGetirAsync(liste);
            return Results.Ok(ogeler.Select(i => new
            {
                kod = i.Kod, baslik = i.Baslik, fiyat = VitrinYardimci.Fiyat(i.Fiyat, i.Tur), konum = VitrinYardimci.Konum(i.Il, i.Ilce, i.Mahalle),
                oda = i.OdaSayisi, m2 = i.M2, tarih = VitrinYardimci.Tarih(i.OlusturmaTarihi), kapak = VitrinYardimci.FotoUrl(i.KapakYolu),
                eskiFiyat = i.Dusus is { } d ? VitrinYardimci.Fiyat(d.EskiFiyat, i.Tur) : null, dususYuzde = i.Dusus?.Yuzde, danisman = i.DanismanAdi
            }));
        }).AllowAnonymous();

        var g = app.MapGroup("/i/{kod}").AllowAnonymous();

        g.MapGet("/slotlar", async (string kod, string? tarih, EmlakDbContext db, TimeProvider zaman) =>
        {
            if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
                return Yardimcilar.Hata(400, "Tarih 'yyyy-MM-dd' biçiminde olmalı.");
            var simdi = zaman.GetUtcNow().UtcDateTime;
            var bugun = Zaman.YerelTarih(simdi);
            if (t < bugun || t > bugun.AddDays(SlotServisi.MaksimumGunIleri))
                return Yardimcilar.Hata(400, $"Tarih bugün ile {SlotServisi.MaksimumGunIleri} gün sonrası arasında olmalı.");
            var ilan = await db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.HerkeseAcikKod == kod && i.Durum == IlanDurumu.Aktif);
            if (ilan is null) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            var slotlar = await BosSlotlarAsync(db, ilan.EmlakciId, t, simdi);
            return Results.Ok(slotlar.Select(s => new SlotDto(s, Zaman.YerelDen(s).ToString("HH:mm", CultureInfo.InvariantCulture))));
        });

        // durum=ekle|kaldir verilirse işlem eşgüçlüdür (tarayıcıdaki localStorage ile senkron kalır); verilmezse aç/kapa.
        g.MapPost("/favori", async (string kod, string? durum, HttpContext http, EmlakDbContext db) =>
        {
            var ilan = await db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.HerkeseAcikKod == kod && i.Durum == IlanDurumu.Aktif);
            if (ilan is null) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            var z = ZiyaretciKodu(http);
            var mevcut = await db.Favoriler.FirstOrDefaultAsync(f => f.IlanId == ilan.Id && f.ZiyaretciKodu == z);
            bool favori;
            var istenen = durum?.ToLowerInvariant() switch { "ekle" => true, "kaldir" => false, _ => mevcut is null };
            if (!istenen && mevcut is not null) { db.Favoriler.Remove(mevcut); favori = false; }
            else if (istenen && mevcut is null) { db.Favoriler.Add(new Favori { IlanId = ilan.Id, ZiyaretciKodu = z }); favori = true; }
            else favori = istenen;
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) { favori = true; } // eşzamanlı ekleme: zaten favoride
            return Results.Ok(new { favori, sayi = await db.Favoriler.CountAsync(f => f.IlanId == ilan.Id) });
        }).RequireRateLimiting("favori");

        g.MapPost("/randevu", async (string kod, RandevuTalepDto d, EmlakDbContext db, TimeProvider zaman, IConfiguration cfg) =>
        {
            var ilan = await db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.HerkeseAcikKod == kod);
            if (ilan is null || ilan.Durum == IlanDurumu.Pasif) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            if (ilan.Durum != IlanDurumu.Aktif) return Yardimcilar.Hata(400, "Bu ilan için artık randevu alınamıyor.");
            // Bal küpü: gizli alanı dolduran bot sessizce "başarılı" görür, hiçbir şey kaydedilmez.
            if (!string.IsNullOrWhiteSpace(d.Web)) return Results.Ok(new { mesaj = RandevuOnayMesaji, id = 0 });
            if (string.IsNullOrWhiteSpace(d.Ad)) return Yardimcilar.Hata(400, "Ad soyad gerekli.");
            var telefon = d.Telefon.Trim();
            var rakamlar = new string(telefon.Where(char.IsDigit).ToArray());
            var simdi = zaman.GetUtcNow().UtcDateTime;
            // Aynı telefondan çok sayıda bekleyen talep (spam) engellenir; tarihi geçmiş talepler sayılmaz.
            var sonEk = rakamlar.Length > 10 ? rakamlar[^10..] : rakamlar;
            // Telefonlar farklı biçimlerde (boşluklu/tireli) saklanabildiği için rakamlar bellekte karşılaştırılır.
            var bekleyenTelefonlar = await db.Randevular.AsNoTracking().IgnoreQueryFilters().Where(r => r.Durum == RandevuDurumu.Bekliyor && r.Bitis > simdi).Select(r => r.TalepEdenTelefon).ToListAsync();
            var bekleyenler = bekleyenTelefonlar.Count(t => { var x = new string(t.Where(char.IsDigit).ToArray()); return x.Length > 0 && (x.EndsWith(sonEk) || sonEk.EndsWith(x)); });
            if (bekleyenler >= cfg.GetValue("RateLimit:bekleyenTalep", MaksBekleyenTalep))
                return Yardimcilar.Hata(429, "Bu telefon numarasıyla bekleyen çok sayıda talep var. Danışmanımız dönüş yapana kadar lütfen bekleyin.");

            var bas = Zaman.UtcDuzelt(d.Baslangic);
            var yerelTarih = Zaman.YerelTarih(bas);
            // Geçerli (çalışma saati içinde, hizalı, gelecekte) bir slot mu?
            var saatler = await db.MusaitSaatler.AsNoTracking().IgnoreQueryFilters().Where(s => s.EmlakciId == ilan.EmlakciId).ToListAsync();
            var gecerli = SlotServisi.BosSlotlar(yerelTarih, saatler, Array.Empty<(DateTime, DateTime)>(), simdi);
            if (!gecerli.Contains(bas) || yerelTarih > Zaman.YerelTarih(simdi).AddDays(SlotServisi.MaksimumGunIleri))
                return Yardimcilar.Hata(400, "Seçilen saat geçerli bir randevu saati değil.");

            var r = new Randevu
            {
                EmlakciId = ilan.EmlakciId, // talep ilanın sahibi olan emlakçıya gider
                IlanId = ilan.Id, TalepEdenAd = d.Ad.Trim(), TalepEdenTelefon = telefon,
                Not = string.IsNullOrWhiteSpace(d.Not) ? null : d.Not.Trim(),
                Baslangic = bas, Bitis = bas + SlotServisi.SlotSuresi, Durum = RandevuDurumu.Bekliyor
            };
            db.Randevular.Add(r);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException e) when (Yardimcilar.CakismaMi(e))
            { return Yardimcilar.Hata(409, "Seçtiğiniz saat az önce başka biri tarafından alındı. Lütfen başka bir saat seçin."); }
            return Results.Ok(new { mesaj = RandevuOnayMesaji, id = r.Id });
        }).Dogrula().RequireRateLimiting("randevu");
    }

    /// <summary>İlan sahibinin (emlakçının) çalışma saatlerinden, kendi dolu randevularını çıkararak boş slotlar.</summary>
    public static async Task<List<DateTime>> BosSlotlarAsync(EmlakDbContext db, int? emlakciId, DateOnly tarih, DateTime simdi)
    {
        var saatler = await db.MusaitSaatler.AsNoTracking().IgnoreQueryFilters().Where(s => s.EmlakciId == emlakciId).ToListAsync();
        var bas = Zaman.UtcYap(tarih, TimeOnly.MinValue);
        var bit = bas.AddDays(1);
        var mesgul = await db.Randevular.AsNoTracking().IgnoreQueryFilters()
            .Where(r => r.EmlakciId == emlakciId && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi) && r.Baslangic < bit && r.Bitis > bas)
            .Select(r => new { r.Baslangic, r.Bitis }).ToListAsync();
        return SlotServisi.BosSlotlar(tarih, saatler, mesgul.Select(m => (m.Baslangic, m.Bitis)), simdi);
    }
}
