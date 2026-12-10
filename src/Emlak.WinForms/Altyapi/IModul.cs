namespace Emlak.WinForms.Altyapi;

/// <summary>Ana formun içerik alanında gösterilen bir sayfanın (modülün) sözleşmesi.</summary>
public interface IModul
{
    string Baslik { get; }

    /// <summary>Verileri veritabanından yeniden yükler. Hatalar modül içinde kullanıcıya gösterilir; çağıranı çökertmez.</summary>
    Task YenileAsync();
}
