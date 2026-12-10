namespace Emlak.Data.Services;

public class DepolamaAyarlari { public string Yol { get; set; } = ""; }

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
