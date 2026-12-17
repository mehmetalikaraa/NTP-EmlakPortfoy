using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Emlak.Data.Services;

/// <summary>Emlakçı hesapları: kayıt olma ve giriş. Şifreler ASP.NET Core Identity PasswordHasher ile saklanır.</summary>
public class HesapServisi
{
    public const int EnAzSifreUzunlugu = 6;
    private static readonly PasswordHasher<Kullanici> Hasher = new();
    private static readonly string SahteHash = Hasher.HashPassword(new Kullanici(), "sahte-sifre-zaman-esitleme");

    private readonly EmlakDbContext _db;
    public HesapServisi(EmlakDbContext db) { _db = db; }

    /// <summary>Kullanıcı adı ve şifre doğruysa hesabı, değilse null döndürür (hangisinin yanlış olduğu söylenmez).</summary>
    public async Task<Kullanici?> GirisAsync(string kullaniciAdi, string sifre, CancellationToken ct = default)
    {
        var ad = Normalize(kullaniciAdi);
        var k = await _db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(x => x.KullaniciAdi == ad, ct);
        // Kullanıcı yoksa da hash doğrulaması yapılır ki yanıt süresi kullanıcının var olup olmadığını sızdırmasın.
        if (k is null) { Hasher.VerifyHashedPassword(new Kullanici(), SahteHash, sifre ?? ""); return null; }
        return Hasher.VerifyHashedPassword(k, k.SifreHash, sifre ?? "") == PasswordVerificationResult.Failed ? null : k;
    }

    /// <summary>
    /// Yeni emlakçı hesabı açar, varsayılan çalışma saatlerini ekler. Açılan ilk hesapsa tek emlakçılı sürümden kalan
    /// sahipsiz kayıtlar (ilanlar, müşteriler, randevular...) bu hesaba aktarılır.
    /// </summary>
    public async Task<Kullanici> KayitOlAsync(KayitDto dto, CancellationToken ct = default)
    {
        Dogrulayici.Dogrula(dto);
        var ad = Normalize(dto.KullaniciAdi);
        if (await _db.Kullanicilar.AnyAsync(x => x.KullaniciAdi == ad, ct))
            throw new DogrulamaHatasi("Bu kullanıcı adı alınmış; başka bir ad seçin.");

        var k = new Kullanici { KullaniciAdi = ad, AdSoyad = dto.AdSoyad.Trim(), Telefon = string.IsNullOrWhiteSpace(dto.Telefon) ? null : dto.Telefon.Trim() };
        k.SifreHash = Hasher.HashPassword(k, dto.Sifre);
        _db.Kullanicilar.Add(k);
        try { await _db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { throw new DogrulamaHatasi("Bu kullanıcı adı alınmış; başka bir ad seçin."); }

        await VeritabaniHazirlayici.SahipsizKayitlariAktarAsync(_db, ct);
        await VeritabaniHazirlayici.CalismaSaatleriniTohumlaAsync(_db, k, ct);
        await _db.SaveChangesAsync(ct);
        return k;
    }

    public Task<Kullanici?> GetirAsync(int id, CancellationToken ct = default) =>
        _db.Kullanicilar.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);

    /// <summary>Kullanıcı adları büyük/küçük harf ve baştaki/sondaki boşluk fark etmeksizin aynı kabul edilir.</summary>
    public static string Normalize(string? kullaniciAdi) => (kullaniciAdi ?? "").Trim().ToLowerInvariant();
}
