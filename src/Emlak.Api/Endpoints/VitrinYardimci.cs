using System.Globalization;
using System.Text.RegularExpressions;
using Emlak.Data.Services;
using Emlak.Shared;

namespace Emlak.Api.Endpoints;

/// <summary>Herkese açık sitenin ortak biçimlendirme yardımcıları (tr-TR).</summary>
public static partial class VitrinYardimci
{
    public static readonly CultureInfo Tr = new("tr-TR");

    public static string Fiyat(decimal fiyat, IlanTuru tur) => fiyat.ToString("N0", Tr) + " ₺" + (tur == IlanTuru.Kiralik ? " / ay" : "");
    public static string Tur(IlanTuru t) => t == IlanTuru.Satilik ? "Satılık" : "Kiralık";
    public static string Tip(IlanTipi t) => t switch { IlanTipi.Daire => "Daire", IlanTipi.Villa => "Villa", IlanTipi.Arsa => "Arsa", _ => "İşyeri" };
    public static string Tarih(DateTime utc) => Zaman.YerelDen(utc).ToString("d MMMM yyyy", Tr);
    public static string Konum(string il, string ilce, string? mahalle) => (string.IsNullOrWhiteSpace(mahalle) ? "" : mahalle + ", ") + ilce + " / " + il;

    // Yüklenen dosyalar "{ilanId}/{guid}.jpg|png|webp" biçimindedir; başka her şey (.., mutlak yol, şema) reddedilir.
    [GeneratedRegex(@"^[0-9]+/[A-Za-z0-9]{8,64}\.(jpg|jpeg|png|webp)$", RegexOptions.IgnoreCase)]
    private static partial Regex FotoYoluDeseni();

    /// <summary>Doğrulanmış fotoğraf URL'si; geçersiz/boş yol için null.</summary>
    public static string? FotoUrl(string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol)) return null;
        var d = yol.Replace('\\', '/');
        return FotoYoluDeseni().IsMatch(d) ? "/foto/" + d : null;
    }
}
