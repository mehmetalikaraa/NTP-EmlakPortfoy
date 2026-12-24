using Emlak.Shared;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Emlak.Api.Endpoints;

public static class IlanEndpoints
{
    private const long MaksFotoBoyut = 5 * 1024 * 1024;
    private const int MaksFotoSayisi = 20;

    public static void MapIlanlar(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/ilanlar");

        g.MapGet("", async (EmlakDbContext db, string? durum, string? tur, string? tip, string? il, string? ilce,
            decimal? minFiyat, decimal? maxFiyat, string? q, int? sayfa, int? sayfaBoyutu, bool? benim) =>
        {
            if (!Yardimcilar.EnumCoz(durum, out IlanDurumu? dr) | !Yardimcilar.EnumCoz(tur, out IlanTuru? tr) | !Yardimcilar.EnumCoz(tip, out IlanTipi? tp))
                return Yardimcilar.Hata(400, "durum, tur veya tip değeri geçersiz.");
            var s = Math.Max(sayfa ?? 1, 1);
            var b = Math.Clamp(sayfaBoyutu ?? 20, 1, 100);
            var sorgu = db.Ilanlar.AsNoTracking().AsQueryable();
            if (dr is not null) sorgu = sorgu.Where(i => i.Durum == dr);
            if (tr is not null) sorgu = sorgu.Where(i => i.Tur == tr);
            if (tp is not null) sorgu = sorgu.Where(i => i.Tip == tp);
            if (!string.IsNullOrWhiteSpace(il)) sorgu = sorgu.Where(i => EF.Functions.ILike(i.Il, il.Trim()));
            if (!string.IsNullOrWhiteSpace(ilce)) sorgu = sorgu.Where(i => EF.Functions.ILike(i.Ilce, ilce.Trim()));
            if (minFiyat is not null) sorgu = sorgu.Where(i => i.Fiyat >= minFiyat);
            if (maxFiyat is not null) sorgu = sorgu.Where(i => i.Fiyat <= maxFiyat);
            if (!string.IsNullOrWhiteSpace(q))
                sorgu = sorgu.Where(i => EF.Functions.ILike(i.Baslik, "%" + EscapeLike(q.Trim()) + "%"));
            // benim=true: İlanlarım (yalnızca oturum açmış emlakçının ilanları); yoksa tüm emlakçıların ilanları.
            if (benim == true) sorgu = sorgu.Where(i => i.EmlakciId == db.AktifEmlakciId);
            var toplam = await sorgu.CountAsync();
            var liste = await sorgu.Include(i => i.Fotograflar).Include(i => i.Emlakci).OrderByDescending(i => i.OlusturmaTarihi).ThenByDescending(i => i.Id)
                .Skip((s - 1) * b).Take(b).ToListAsync();
            return Results.Ok(new SayfaliSonuc<IlanDto>(liste.Select(i => i.ToDto()).ToList(), toplam, s, b));
        });

        g.MapGet("/{id:int}", async (int id, EmlakDbContext db) =>
            await db.Ilanlar.AsNoTracking().Include(i => i.Fotograflar).Include(i => i.Emlakci).FirstOrDefaultAsync(i => i.Id == id) is { } i
                ? Results.Ok(i.ToDto()) : Yardimcilar.Hata(404, "İlan bulunamadı."));

        // Yalnızca ilanın sahibi (yetki: FiyatGecmisiServisi).
        g.MapGet("/{id:int}/fiyat-gecmisi", async (int id, EmlakDbContext db, CancellationToken ct) =>
            Results.Ok((await new FiyatGecmisiServisi(db).ListeleAsync(id, ct)).Select(f => f.ToDto())));

        g.MapPost("", async (IlanKaydetDto d, EmlakDbContext db) =>
        {
            if (await EvSahibiGecersizMi(db, d.EvSahibiId)) return Yardimcilar.Hata(400, "Ev sahibi bulunamadı.");
            var ilan = new Ilan { Durum = d.Durum ?? IlanDurumu.Aktif, EmlakciId = db.AktifEmlakciId };
            Uygula(ilan, d);
            for (int deneme = 0; ; deneme++)
            {
                ilan.HerkeseAcikKod = IlanKodUretici.Uret();
                db.Ilanlar.Add(ilan);
                try { await db.SaveChangesAsync(); break; }
                catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" } && deneme < 5)
                { db.Entry(ilan).State = EntityState.Detached; } // kod çakıştı, yeniden dene
            }
            return Results.Created($"/api/ilanlar/{ilan.Id}", ilan.ToDto());
        }).Dogrula();

        g.MapPut("/{id:int}", async (int id, IlanKaydetDto d, EmlakDbContext db) =>
        {
            var ilan = await db.Ilanlar.Include(i => i.Fotograflar).FirstOrDefaultAsync(i => i.Id == id);
            if (ilan is null) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            if (Yardimcilar.SahipDegilse(db, ilan) is { } yasak) return yasak;
            if (await EvSahibiGecersizMi(db, d.EvSahibiId)) return Yardimcilar.Hata(400, "Ev sahibi bulunamadı.");
            Uygula(ilan, d);
            if (d.Durum is { } durum) ilan.Durum = durum;
            ilan.GuncellemeTarihi = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(ilan.ToDto());
        }).Dogrula();

        g.MapPatch("/{id:int}/durum", async (int id, DurumDegistirDto d, EmlakDbContext db) =>
        {
            var ilan = await db.Ilanlar.Include(i => i.Fotograflar).FirstOrDefaultAsync(i => i.Id == id);
            if (ilan is null) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            if (Yardimcilar.SahipDegilse(db, ilan) is { } yasak) return yasak;
            ilan.Durum = d.Durum;
            ilan.GuncellemeTarihi = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(ilan.ToDto());
        });

        g.MapDelete("/{id:int}", async (int id, EmlakDbContext db, DosyaDepolama depo) =>
        {
            var ilan = await db.Ilanlar.Include(i => i.Fotograflar).FirstOrDefaultAsync(i => i.Id == id);
            if (ilan is null) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            if (Yardimcilar.SahipDegilse(db, ilan) is { } yasak) return yasak;
            var dosyalar = ilan.Fotograflar.Select(f => f.DosyaYolu).ToList();
            db.Ilanlar.Remove(ilan);
            await db.SaveChangesAsync();
            foreach (var d in dosyalar) DosyaSil(depo, d);
            return Results.NoContent();
        });

        g.MapPost("/{id:int}/fotograf", async (int id, IFormFile dosya, EmlakDbContext db, DosyaDepolama depo) =>
        {
            var ilan = await db.Ilanlar.Include(i => i.Fotograflar).FirstOrDefaultAsync(i => i.Id == id);
            if (ilan is null) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            if (Yardimcilar.SahipDegilse(db, ilan) is { } yasak) return yasak;
            if (ilan.Fotograflar.Count >= MaksFotoSayisi) return Yardimcilar.Hata(400, $"Bir ilana en fazla {MaksFotoSayisi} fotoğraf eklenebilir.");
            if (dosya.Length == 0 || dosya.Length > MaksFotoBoyut) return Yardimcilar.Hata(400, "Fotoğraf 5 MB'tan küçük olmalı.");
            var baslik = new byte[12];
            await using var akis = dosya.OpenReadStream();
            var okunan = await akis.ReadAtLeastAsync(baslik, baslik.Length, false);
            var uzanti = UzantiBul(baslik.AsSpan(0, okunan));
            if (uzanti is null) return Yardimcilar.Hata(400, "Yalnızca JPEG, PNG veya WebP yüklenebilir.");
            var goreli = $"{id}/{Guid.NewGuid():N}{uzanti}";
            // Fotoğraf veritabanına yazılır (sunucunun diski kalıcı olmayabilir; masaüstü de buradan okur).
            using var bellek = new MemoryStream();
            await bellek.WriteAsync(baslik.AsMemory(0, okunan));
            await akis.CopyToAsync(bellek);
            var foto = new IlanFotografi { IlanId = id, DosyaYolu = goreli, Sira = ilan.Fotograflar.Count == 0 ? 0 : ilan.Fotograflar.Max(f => f.Sira) + 1 };
            db.IlanFotograflari.Add(foto);
            db.IlanFotografVerileri.Add(new IlanFotografVerisi { Foto = foto, Veri = bellek.ToArray() });
            await db.SaveChangesAsync();
            return Results.Created($"/api/ilanlar/{id}", new FotografDto(foto.Id, DtoEslemeleri.FotoUrl(foto.DosyaYolu), foto.Sira));
        }).DisableAntiforgery();

        g.MapDelete("/{id:int}/fotograf/{fotoId:int}", async (int id, int fotoId, EmlakDbContext db, DosyaDepolama depo) =>
        {
            var foto = await db.IlanFotograflari.Include(f => f.Ilan).FirstOrDefaultAsync(f => f.Id == fotoId && f.IlanId == id);
            if (foto is null) return Yardimcilar.Hata(404, "Fotoğraf bulunamadı.");
            if (Yardimcilar.SahipDegilse(db, foto.Ilan!) is { } yasak) return yasak;
            db.IlanFotograflari.Remove(foto);
            await db.SaveChangesAsync();
            DosyaSil(depo, foto.DosyaYolu);
            return Results.NoContent();
        });

        g.MapGet("/{id:int}/eslesen-musteriler", async (int id, EmlakDbContext db, EslestirmeServisi es, int? minUyum) =>
        {
            var ilan = await db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id);
            if (ilan is null) return Yardimcilar.Hata(404, "İlan bulunamadı.");
            var esik = minUyum ?? EslestirmeServisi.VarsayilanEsik;
            var sonuc = (await db.Musteriler.AsNoTracking().ToListAsync())
                .Select(m => new EslesenMusteriDto(m.ToDto(), es.Puanla(m, ilan)))
                .Where(x => x.Uyum >= esik && x.Uyum > 0).OrderByDescending(x => x.Uyum).ThenBy(x => x.Musteri.AdSoyad).ToList();
            return Results.Ok(sonuc);
        });
    }

    private static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static async Task<bool> EvSahibiGecersizMi(EmlakDbContext db, int? id) =>
        id is not null && !await db.EvSahipleri.AnyAsync(e => e.Id == id);

    private static void Uygula(Ilan i, IlanKaydetDto d)
    {
        i.Baslik = d.Baslik.Trim(); i.Aciklama = d.Aciklama; i.Tur = d.Tur; i.Tip = d.Tip; i.Fiyat = d.Fiyat;
        i.Il = d.Il.Trim(); i.Ilce = d.Ilce.Trim(); i.Mahalle = d.Mahalle?.Trim();
        i.OdaSayisi = d.OdaSayisi; i.Oda = IlanKodUretici.OdaToplam(d.OdaSayisi);
        i.M2 = d.M2; i.BinaYasi = d.BinaYasi; i.Kat = d.Kat; i.EvSahibiId = d.EvSahibiId;
        // Konum ya tam (enlem+boylam) ya da hiç saklanır.
        (i.Enlem, i.Boylam) = d.Enlem is { } en && d.Boylam is { } boy ? (en, boy) : ((double?)null, (double?)null);
    }

    private static void DosyaSil(DosyaDepolama depo, string goreli)
    {
        try { var t = depo.TamYol(goreli); if (t is not null && File.Exists(t)) File.Delete(t); } catch (IOException) { }
    }

    internal static string? UzantiBul(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
        if (b.Length >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return ".webp";
        return null;
    }
}
