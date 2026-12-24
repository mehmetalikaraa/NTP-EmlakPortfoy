using System.Globalization;
using Emlak.Data.Models;
using Emlak.Shared;

namespace Emlak.Data.Services;

/// <summary>Telefon numarası karşılaştırma ve uluslararası biçime çevirme.</summary>
public static class TelefonNumarasi
{
    /// <summary>
    /// "0532 111 22 33", "+90 (532) 111 22 33", "532 111 22 33" gibi yazımları "905321112233" yapar (wa.me biçimi).
    /// Başında + ya da 00 olan yabancı numaralar olduğu gibi kalır. Eksik ya da anlaşılmayan numarada null döner.
    /// </summary>
    public static string? Uluslararasi(string? telefon)
    {
        if (string.IsNullOrWhiteSpace(telefon)) return null;
        var r = Rakamlar(telefon);
        var yurtDisiYazimi = telefon.TrimStart().StartsWith('+');
        if (!yurtDisiYazimi && r.StartsWith("00")) { r = r[2..]; yurtDisiYazimi = true; }

        // "+90 0532 ..." yazımındaki fazladan sıfır atılır.
        if (r.Length == 13 && r.StartsWith("900")) return "90" + r[3..];
        if (r.Length == 12 && r.StartsWith("90")) return r;
        if (yurtDisiYazimi) return r.Length is >= 8 and <= 15 && !r.StartsWith("90") ? r : null;
        if (r.Length == 11 && r[0] == '0' && r[1] != '0') return "90" + r[1..];
        if (r.Length == 10 && r[0] != '0') return "90" + r;
        return null;
    }

    /// <summary>Aynı kişiyi bulmak için karşılaştırma anahtarı: çözülebiliyorsa uluslararası biçim, yoksa yalnızca rakamlar. Rakam yoksa null.</summary>
    public static string? Anahtar(string? telefon) =>
        Uluslararasi(telefon) ?? (Rakamlar(telefon) is { Length: > 0 } r ? r : null);

    private static string Rakamlar(string? s) => new((s ?? "").Where(char.IsAsciiDigit).ToArray());
}

/// <summary>
/// WhatsApp bağlantısı ve hazır mesajlar. Hiçbir şey göndermez: wa.me adresi WhatsApp'ı mesaj yazılmış olarak açar,
/// "Gönder"e emlakçı basar.
/// </summary>
public static class WhatsApp
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>wa.me adresi; numara geçersizse null.</summary>
    public static string? Baglanti(string? telefon, string? mesaj = null) =>
        TelefonNumarasi.Uluslararasi(telefon) is not { } no ? null
        : string.IsNullOrWhiteSpace(mesaj) ? $"https://wa.me/{no}" : $"https://wa.me/{no}?text={Uri.EscapeDataString(mesaj)}";

    public static string Selam(string ad) => $"Merhaba {ad.Trim()},";

    /// <param name="link">İlanın herkese açık sayfası (/i/{kod}).</param>
    public static string IlanMesaji(string musteriAdi, Ilan ilan, string link)
    {
        var ozet = string.Join(" · ", new[]
        {
            ilan.Tur == IlanTuru.Satilik ? "Satılık" : "Kiralık",
            ilan.OdaSayisi,
            ilan.M2 is { } m ? $"{m.ToString("N0", Tr)} m²" : null,
            $"{ilan.Ilce} / {ilan.Il}"
        }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return string.Join("\n", Selam(musteriAdi), "ilginizi çekebilecek bir ilan:", "", ilan.Baslik, ozet, ilan.Fiyat.ToString("N0", Tr) + " ₺", link);
    }

    /// <summary>Randevunun durumuna uygun mesaj: onay, talebin alındığı bilgisi ya da olmadığı.</summary>
    public static string RandevuMesaji(string ad, string ilanBasligi, DateTime baslangicUtc, RandevuDurumu durum)
    {
        var zaman = Zaman.YerelDen(baslangicUtc).ToString("d MMMM dddd 'saat' HH:mm", Tr);
        var cumle = durum switch
        {
            RandevuDurumu.Onaylandi => $"{zaman} randevunuz onaylandı.",
            RandevuDurumu.Bekliyor => $"{zaman} için randevu talebinizi aldık, kısa sürede dönüş yapacağız.",
            _ => $"{zaman} randevusu maalesef gerçekleşemeyecek. Size uygun başka bir gün belirleyelim mi?"
        };
        return string.Join("\n", Selam(ad), cumle, "İlan: " + ilanBasligi);
    }
}
