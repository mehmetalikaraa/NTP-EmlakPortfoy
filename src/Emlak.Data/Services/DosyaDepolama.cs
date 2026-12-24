using Emlak.Data.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Emlak.Data.Services;

public class DepolamaAyarlari
{
    public string Yol { get; set; } = "";

    /// <summary>
    /// API ve masaüstü uygulamalarının ortak fotoğraf klasörü: EMLAK_YUKLEME ortam değişkeni,
    /// yoksa %LOCALAPPDATA%\Emlak\yuklemeler. Hepsi aynı klasörü kullanmazsa bir uygulamanın
    /// yüklediği fotoğraf diğerinde (ör. mobil panelde) görünmez.
    /// </summary>
    public static string VarsayilanYol(Func<string, string?>? ortam = null)
    {
        var env = (ortam ?? Environment.GetEnvironmentVariable)("EMLAK_YUKLEME");
        return !string.IsNullOrWhiteSpace(env)
            ? env.Trim()
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Emlak", "yuklemeler");
    }
}

/// <summary>
/// Fotoğraf dosyaları. Asıl kopya veritabanındadır (ilan_fotograf_verileri); bu klasör yerel önbellektir.
/// <see cref="TamYol"/> dosya yerelde yoksa veritabanından indirip klasöre yazar, böylece başka bilgisayarda
/// (ya da sunucuda) yüklenmiş fotoğraflar da görünür.
/// </summary>
public class DosyaDepolama
{
    public string Kok { get; }

    /// <summary>Yerelde olmayan dosyanın baytlarını getirir (dosya yolu → baytlar). Atanmamışsa yalnızca disk kullanılır.</summary>
    public Func<string, byte[]?>? Uzak { get; set; }

    public DosyaDepolama(DepolamaAyarlari a)
    {
        Kok = Path.GetFullPath(a.Yol);
        Directory.CreateDirectory(Kok);
    }

    /// <summary>Veritabanından okuyan kaynağı bağlar.</summary>
    public DosyaDepolama VeritabanindanOku(string baglanti)
    {
        Uzak = yol => FotografVerileri.Oku(baglanti, yol);
        return this;
    }

    /// <summary>Göreli yolu kök içinde çözer, indirme yapmaz (dosya var olmayabilir); kökün dışına çıkmaya çalışırsa null.</summary>
    public string? YerelYol(string goreli)
    {
        var tam = Path.GetFullPath(Path.Combine(Kok, goreli));
        return tam.StartsWith(Kok + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? tam : null;
    }

    /// <summary>
    /// <see cref="YerelYol"/> gibi çözer; ek olarak dosya yerelde yoksa ve <see cref="Uzak"/>
    /// tanımlıysa indirilip önbelleğe yazılır (indirilemezse yol yine döner, dosya yoktur).
    /// </summary>
    public string? TamYol(string goreli)
    {
        if (YerelYol(goreli) is not { } tam) return null;
        if (Uzak is not null && !File.Exists(tam))
        {
            try
            {
                if (Uzak(goreli.Replace('\\', '/')) is { Length: > 0 } veri)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(tam)!);
                    var gecici = tam + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        File.WriteAllBytes(gecici, veri);
                        File.Move(gecici, tam, overwrite: true);
                    }
                    finally { File.Delete(gecici); } // aynı dosya eşzamanlı indirilip taşınamadıysa artık kalmasın
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NpgsqlException or TimeoutException) { /* fotoğraf görünmez, uygulama çalışmaya devam eder */ }
        }
        return tam;
    }
}

/// <summary>Fotoğraf baytlarını veritabanında okuma/yazma yardımcıları.</summary>
public static class FotografVerileri
{
    public static byte[]? Oku(string baglanti, string dosyaYolu)
    {
        using var c = new NpgsqlConnection(baglanti);
        c.Open();
        using var k = c.CreateCommand();
        k.CommandText = "SELECT v.veri FROM ilan_fotograf_verileri v JOIN ilan_fotograflari f ON f.id = v.foto_id WHERE f.dosya_yolu = @y LIMIT 1";
        k.Parameters.AddWithValue("y", dosyaYolu);
        return k.ExecuteScalar() as byte[];
    }

    /// <summary>
    /// Veritabanında içeriği olmayan fotoğraf kayıtlarını yerel klasörden yükler (fotoğrafları eskiden yalnızca
    /// diske yazan sürümden geçiş). Yerelde dosyası olmayanlar atlanır. Yüklenen sayıyı döndürür.
    /// </summary>
    public static async Task<int> EksikleriYukleAsync(EmlakDbContext db, DosyaDepolama depo, CancellationToken ct = default)
    {
        var eksikler = await db.IlanFotograflari.AsNoTracking()
            .Where(f => !db.IlanFotografVerileri.Any(v => v.FotoId == f.Id))
            .Select(f => new { f.Id, f.DosyaYolu }).ToListAsync(ct);
        var sayi = 0;
        foreach (var f in eksikler)
        {
            var tam = Path.GetFullPath(Path.Combine(depo.Kok, f.DosyaYolu));
            if (!tam.StartsWith(depo.Kok + Path.DirectorySeparatorChar, StringComparison.Ordinal) || !File.Exists(tam)) continue;
            db.IlanFotografVerileri.Add(new IlanFotografVerisi { FotoId = f.Id, Veri = await File.ReadAllBytesAsync(tam, ct) });
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            sayi++;
        }
        return sayi;
    }
}
