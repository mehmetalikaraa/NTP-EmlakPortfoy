using System.ComponentModel.DataAnnotations;
using Emlak.Api.Models;
using Emlak.Shared;
using Npgsql;

namespace Emlak.Api.Endpoints;

public static class Yardimcilar
{
    public static IlanDto ToDto(this Ilan i) => new(
        i.Id, i.Baslik, i.Aciklama, i.Tur, i.Tip, i.Fiyat, i.Il, i.Ilce, i.Mahalle, i.OdaSayisi, i.Oda, i.M2, i.BinaYasi, i.Kat,
        i.Durum, i.EvSahibiId, i.OlusturmaTarihi, i.GuncellemeTarihi, i.HerkeseAcikKod, i.GoruntulenmeSayisi,
        i.Fotograflar.OrderBy(f => f.Sira).ThenBy(f => f.Id).Select(f => new FotografDto(f.Id, FotoUrl(f.DosyaYolu), f.Sira)).ToList());

    public static string FotoUrl(string yol) => "/foto/" + yol.Replace('\\', '/');

    public static MusteriDto ToDto(this Musteri m) => new()
    {
        Id = m.Id, AdSoyad = m.AdSoyad, Telefon = m.Telefon, Email = m.Email, Not = m.Not, ArananTur = m.ArananTur,
        MinFiyat = m.MinFiyat, MaxFiyat = m.MaxFiyat, ArananIl = m.ArananIl, ArananIlce = m.ArananIlce,
        MinOda = m.MinOda, MaxOda = m.MaxOda, MinM2 = m.MinM2, MaxM2 = m.MaxM2, OlusturmaTarihi = m.OlusturmaTarihi
    };

    public static void Uygula(this Musteri m, MusteriDto d)
    {
        m.AdSoyad = d.AdSoyad.Trim(); m.Telefon = d.Telefon; m.Email = d.Email; m.Not = d.Not; m.ArananTur = d.ArananTur;
        m.MinFiyat = d.MinFiyat; m.MaxFiyat = d.MaxFiyat; m.ArananIl = d.ArananIl; m.ArananIlce = d.ArananIlce;
        m.MinOda = d.MinOda; m.MaxOda = d.MaxOda; m.MinM2 = d.MinM2; m.MaxM2 = d.MaxM2;
    }

    public static RandevuDto ToDto(this Randevu r) => new(
        r.Id, r.IlanId, r.Ilan?.Baslik, r.MusteriId, r.TalepEdenAd, r.TalepEdenTelefon,
        DateTime.SpecifyKind(r.Baslangic, DateTimeKind.Utc), DateTime.SpecifyKind(r.Bitis, DateTimeKind.Utc), r.Durum, r.Not, r.OlusturmaTarihi);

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
