using Emlak.Api.Services;
using Emlak.Shared;

namespace Emlak.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", async (GirisDto g, HesapServisi hesaplar, JwtServisi jwt) =>
        {
            var k = await hesaplar.GirisAsync(g.KullaniciAdi, g.Sifre);
            if (k is null) return Yardimcilar.Hata(StatusCodes.Status401Unauthorized, "Kullanıcı adı veya şifre hatalı.");
            return Results.Ok(Token(jwt, k));
        }).Dogrula().RequireRateLimiting("giris").AllowAnonymous();

        // Yeni emlakçı hesabı. Açılan ilk hesap, tek emlakçılı sürümden kalan kayıtları devralır.
        app.MapPost("/api/auth/kayit", async (KayitDto d, HesapServisi hesaplar, JwtServisi jwt) =>
        {
            var k = await hesaplar.KayitOlAsync(d);
            return Results.Ok(Token(jwt, k));
        }).Dogrula().RequireRateLimiting("giris").AllowAnonymous();
    }

    private static TokenDto Token(JwtServisi jwt, Kullanici k)
    {
        var (token, bitis) = jwt.Uret(k);
        return new TokenDto(token, bitis, k.AdSoyad, k.Id, k.Telefon);
    }
}
