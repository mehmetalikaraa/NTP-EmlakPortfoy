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

    // 0,005 derecelik ızgara: Türkiye'de gerçek noktadan en fazla ~350 m sapar.
    private const double KonumIzgarasi = 0.005;

    /// <summary>
    /// Müşteriye gösterilecek yaklaşık konum. Kesin koordinat herkese açık sayfaya yazılmaz; en yakın ızgara noktası verilir.
    /// Sonuç rastgele değildir: aynı ev hep aynı noktayı verir, sayfa yenilenerek ortalaması alınamaz.
    /// </summary>
    public static (double Enlem, double Boylam) YaklasikKonum(double enlem, double boylam) => (Izgaraya(enlem), Izgaraya(boylam));

    private static double Izgaraya(double derece) => Math.Round(Math.Round(derece / KonumIzgarasi) * KonumIzgarasi, 3);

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
