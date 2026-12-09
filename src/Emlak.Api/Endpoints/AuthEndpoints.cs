using Emlak.Api.Data;
using Emlak.Api.Models;
using Emlak.Api.Services;
using Emlak.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", async (GirisDto g, EmlakDbContext db, JwtServisi jwt) =>
        {
            var k = await db.Kullanicilar.FirstOrDefaultAsync(x => x.KullaniciAdi == g.KullaniciAdi);
            var hasher = new PasswordHasher<Kullanici>();
            // Kullanıcı yoksa da hash doğrulaması yapılır ki yanıt süresi kullanıcı varlığını sızdırmasın.
            var sonuc = PasswordVerificationResult.Failed;
            if (k is null) hasher.VerifyHashedPassword(new Kullanici(), DummyHash, g.Sifre);
            else sonuc = hasher.VerifyHashedPassword(k, k.SifreHash, g.Sifre);
            if (k is null || sonuc == PasswordVerificationResult.Failed)
                return Yardimcilar.Hata(StatusCodes.Status401Unauthorized, "Kullanıcı adı veya şifre hatalı.");
            var (token, bitis) = jwt.Uret(k);
            return Results.Ok(new TokenDto(token, bitis, k.AdSoyad));
        }).Dogrula().RequireRateLimiting("giris").AllowAnonymous();
    }

    private static readonly string DummyHash = new PasswordHasher<Kullanici>().HashPassword(new Kullanici(), "dummy-sifre");
}
