using System.Globalization;
using System.Text.RegularExpressions;

namespace Emlak.WinForms.Core.Bicim;

/// <summary>Kullanıcıya gösterilecek form doğrulama hatası (Türkçe mesaj taşır).</summary>
public class FormHatasi : Exception
{
    public string? Alan { get; }
    public FormHatasi(string mesaj, string? alan = null) : base(mesaj) { Alan = alan; }
}

/// <summary>Metin kutularından gelen girdiyi tr-TR kurallarına göre sayıya/saate çevirir. Boş girdi null döner; geçersiz girdi FormHatasi fırlatır.</summary>
public static partial class GirdiAyristirici
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    [GeneratedRegex(@"^\d{1,2}(\+\d{1,2})?$")]
    private static partial Regex OdaDeseni();

    public static decimal? Ondalik(string? metin, string alan)
    {
        if (string.IsNullOrWhiteSpace(metin)) return null;
        var s = metin.Replace("₺", "").Replace("TL", "", StringComparison.OrdinalIgnoreCase).Trim();
        if (decimal.TryParse(s, NumberStyles.Number, Tr, out var v)) return v;
        throw new FormHatasi($"{alan} geçerli bir sayı olmalı.", alan);
    }

    public static int? Tamsayi(string? metin, string alan)
    {
        if (string.IsNullOrWhiteSpace(metin)) return null;
        if (int.TryParse(metin.Trim(), NumberStyles.Integer | NumberStyles.AllowThousands, Tr, out var v)) return v;
        throw new FormHatasi($"{alan} geçerli bir tam sayı olmalı.", alan);
    }

    /// <summary>"3+1", "2", boş. Geçersizse FormHatasi.</summary>
    public static string? OdaSayisi(string? metin)
    {
        if (string.IsNullOrWhiteSpace(metin)) return null;
        var s = metin.Trim().Replace(" ", "");
        if (OdaDeseni().IsMatch(s)) return s;
        throw new FormHatasi("Oda sayısı '3+1' biçiminde olmalı.", "Oda sayısı");
    }

    public static TimeOnly Saat(string? metin, string alan)
    {
        if (TimeOnly.TryParseExact(metin?.Trim(), new[] { "HH:mm", "H:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return t;
        throw new FormHatasi($"{alan} 'SS:DD' biçiminde olmalı (örn. 09:30).", alan);
    }

    /// <summary>Boşluk kırpar; boşsa null.</summary>
    public static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
