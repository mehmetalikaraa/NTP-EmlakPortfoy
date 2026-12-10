using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Core.Servisler;

/// <summary>İlan fotoğrafı yükleme kuralları (API ile aynı: JPEG/PNG/WebP, en çok 5 MB, ilan başına 20).</summary>
public static class FotografKurallari
{
    public const long MaksBoyut = 5 * 1024 * 1024;
    public const int MaksAdet = 20;

    /// <summary>Dosya başlığından (ilk baytlar) uzantıyı bulur; desteklenmiyorsa null.</summary>
    public static string? UzantiBul(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
        if (b.Length >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return ".webp";
        return null;
    }

    /// <summary>Boyut ve adet kurallarını denetler; ihlalde FormHatasi.</summary>
    public static void Dogrula(long boyut, int mevcutAdet)
    {
        if (mevcutAdet >= MaksAdet) throw new FormHatasi($"Bir ilana en fazla {MaksAdet} fotoğraf eklenebilir.");
        if (boyut <= 0) throw new FormHatasi("Seçilen dosya boş.");
        if (boyut > MaksBoyut) throw new FormHatasi("Fotoğraf 5 MB'tan küçük olmalı.");
    }
}
