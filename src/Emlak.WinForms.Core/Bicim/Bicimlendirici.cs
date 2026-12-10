using System.Globalization;
using Emlak.Data.Services;

namespace Emlak.WinForms.Core.Bicim;

/// <summary>Ekranda gösterilen tutar, oda, alan ve tarih metinleri (tr-TR).</summary>
public static class Bicimlendirici
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>1250000 -> "1.250.000 ₺".</summary>
    public static string Para(decimal tutar) => tutar.ToString("N0", Tr) + " ₺";

    public static string Para(decimal? tutar) => tutar is { } t ? Para(t) : "-";

    /// <summary>"3+1" metnini olduğu gibi, boşsa "-" döndürür.</summary>
    public static string Oda(string? odaSayisi) => string.IsNullOrWhiteSpace(odaSayisi) ? "-" : odaSayisi.Trim();

    public static string Metrekare(int? m2) => m2 is { } m ? $"{m.ToString("N0", Tr)} m²" : "-";

    public static string Yuzde(int deger) => $"%{deger}";

    /// <summary>UTC zamanı Türkiye yerel saatine çevirip "gg.AA.yyyy SS:dd" yazar.</summary>
    public static string TarihSaat(DateTime utc) => Zaman.YerelDen(utc).ToString("dd.MM.yyyy HH:mm", Tr);

    public static string Tarih(DateTime utc) => Zaman.YerelDen(utc).ToString("dd.MM.yyyy", Tr);

    public static string Saat(DateTime utc) => Zaman.YerelDen(utc).ToString("HH:mm", Tr);

    /// <summary>Boş/boşluk metni "-" ile değiştirir.</summary>
    public static string Bos(string? s) => string.IsNullOrWhiteSpace(s) ? "-" : s.Trim();

    /// <summary>Müşterinin aradığı aralığı kısa metne çevirir: "3-4 oda", "en az 120 m²" vb. Hiç kriter yoksa "-".</summary>
    public static string Aralik(int? min, int? max, string birim)
    {
        if (min is null && max is null) return "-";
        if (min is { } a && max is { } b) return a == b ? $"{a} {birim}" : $"{a}-{b} {birim}";
        return min is { } en ? $"en az {en} {birim}" : $"en çok {max} {birim}";
    }

    public static string Aralik(decimal? min, decimal? max)
    {
        if (min is null && max is null) return "-";
        if (min is { } a && max is { } b) return $"{Para(a)} - {Para(b)}";
        return min is { } en ? $"en az {Para(en)}" : $"en çok {Para(max!.Value)}";
    }
}
