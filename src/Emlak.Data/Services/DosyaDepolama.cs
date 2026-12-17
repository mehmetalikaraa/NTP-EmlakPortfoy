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

public class DosyaDepolama
{
    public string Kok { get; }
    public DosyaDepolama(DepolamaAyarlari a)
    {
        Kok = Path.GetFullPath(a.Yol);
        Directory.CreateDirectory(Kok);
    }

    /// <summary>Göreli yolu kök içinde çözer; kökün dışına çıkmaya çalışırsa null.</summary>
    public string? TamYol(string goreli)
    {
        var tam = Path.GetFullPath(Path.Combine(Kok, goreli));
        return tam.StartsWith(Kok + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? tam : null;
    }
}
