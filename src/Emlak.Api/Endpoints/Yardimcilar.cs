using System.ComponentModel.DataAnnotations;
using Emlak.Shared;
using Npgsql;

namespace Emlak.Api.Endpoints;

public static class Yardimcilar
{
    /// <summary>Çakışma exclusion constraint'i (SQLSTATE 23P01) ihlali mi?</summary>
    public static bool CakismaMi(Exception e)
    {
        for (var x = e; x is not null; x = x.InnerException)
            if (x is PostgresException { SqlState: "23P01" }) return true;
        return false;
    }

    /// <summary>Boş değer geçerlidir (null); dolu ama tanınmayan değer false döner. Büyük/küçük harf fark etmez.</summary>
    public static bool EnumCoz<T>(string? s, out T? sonuc) where T : struct, Enum
    {
        sonuc = null;
        if (string.IsNullOrWhiteSpace(s)) return true;
        if (Enum.TryParse<T>(s.Trim(), true, out var v) && Enum.IsDefined(v)) { sonuc = v; return true; }
        return false;
    }

    public static IResult Hata(int kod, string mesaj) => Results.Problem(detail: mesaj, statusCode: kod, title: mesaj);

    public const string BaskasininIlani = "Bu ilan başka bir emlakçıya ait; yalnızca görüntüleyebilirsiniz.";

    /// <summary>İlan oturum açmış emlakçıya ait değilse 403 yanıtı, aitse null.</summary>
    public static IResult? SahipDegilse(EmlakDbContext db, Ilan ilan) =>
        db.AktifEmlakciId is { } ben && ilan.EmlakciId == ben ? null : Hata(StatusCodes.Status403Forbidden, BaskasininIlani);

    /// <summary>DataAnnotations doğrulaması yapan endpoint filtresi (minimal API'de varsayılan yok).</summary>
    public static RouteHandlerBuilder Dogrula(this RouteHandlerBuilder b) => b.AddEndpointFilter(async (ctx, next) =>
    {
        var hatalar = new Dictionary<string, string[]>();
        foreach (var arg in ctx.Arguments)
        {
            if (arg is null || arg is string || arg.GetType().IsPrimitive) continue;
            var t = arg.GetType();
            if (t.Namespace?.StartsWith("Emlak.Shared") != true) continue;
            var sonuc = new List<ValidationResult>();
            if (!Validator.TryValidateObject(arg, new ValidationContext(arg), sonuc, true))
                foreach (var s in sonuc)
                    hatalar[s.MemberNames.FirstOrDefault() ?? ""] = new[] { s.ErrorMessage ?? "Geçersiz değer." };
        }
        return hatalar.Count > 0 ? Results.ValidationProblem(hatalar) : await next(ctx);
    });
}
