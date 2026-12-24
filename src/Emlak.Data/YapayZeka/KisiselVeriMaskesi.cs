using System.Text.RegularExpressions;

namespace Emlak.Data.YapayZeka;

/// <summary>Yapay zeka sağlayıcısına gidecek serbest metindeki telefon ve e-postaları gizler.</summary>
public static partial class KisiselVeriMaskesi
{
    public const string TelefonYerine = "(telefon gizli)";
    public const string EpostaYerine = "(e-posta gizli)";

    public static string Gizle(string? metin)
    {
        if (string.IsNullOrEmpty(metin)) return "";
        var s = Eposta().Replace(metin, EpostaYerine);
        s = OnEkliTelefon().Replace(s, TelefonYerine);
        s = OnEksizTelefon().Replace(s, TelefonYerine);
        return YabanciTelefon().Replace(s, TelefonYerine);
    }

    [GeneratedRegex(@"[^\s@<>()\[\],;:]+@[^\s@<>()\[\],;:]+\.[^\s@<>()\[\],;:]+")]
    private static partial Regex Eposta();

    // 0 veya 90 ile başlayan Türkiye numarası; rakamlar nasıl gruplanmış olursa olsun (0532 111 22 33, +90(532)1112233).
    [GeneratedRegex(@"(?<!\d)\+?(?:0090|90|0)[\s.\-()/]*[2-5](?:[\s.\-()/]*\d){9}(?!\d)")]
    private static partial Regex OnEkliTelefon();

    // Öneksiz 10 hane: 532 111 22 33. Fiyatlarla (3.500.000) karışmaması için yalnızca 3-3-2-2 dizilişi.
    [GeneratedRegex(@"(?<!\d)\(?[2-5]\d{2}\)?[\s.\-/]*\d{3}[\s.\-/]*\d{2}[\s.\-/]*\d{2}(?!\d)")]
    private static partial Regex OnEksizTelefon();

    [GeneratedRegex(@"\+\d(?:[\s.\-()/]*\d){8,14}(?!\d)")]
    private static partial Regex YabanciTelefon();
}
