using System.Security.Cryptography;

namespace Emlak.Data.Services;

public static class IlanKodUretici
{
    // Karışabilecek karakterler (0/o, 1/l/i) çıkarıldı.
    private const string Alfabe = "abcdefghjkmnpqrstuvwxyz23456789";

    public static string Uret(int uzunluk = 8)
    {
        Span<char> k = stackalloc char[uzunluk];
        for (int i = 0; i < uzunluk; i++) k[i] = Alfabe[RandomNumberGenerator.GetInt32(Alfabe.Length)];
        return new string(k);
    }

    /// <summary>"3+1" -> 4 (toplam oda), "2" -> 2, geçersiz -> null.</summary>
    public static int? OdaToplam(string? odaSayisi)
    {
        if (string.IsNullOrWhiteSpace(odaSayisi)) return null;
        int toplam = 0;
        foreach (var p in odaSayisi.Split('+'))
        {
            if (!int.TryParse(p.Trim(), out var n)) return null;
            toplam += n;
        }
        return toplam;
    }
}
