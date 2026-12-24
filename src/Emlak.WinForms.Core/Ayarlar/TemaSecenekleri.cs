using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Core.Ayarlar;

/// <summary>
/// Seçilebilen görünüm temaları. Kartlar, menü ve paneller her zaman açık renk çizildiği için yalnızca açık DevExpress
/// temaları sunulur; koyu temalarda yazılar okunmaz olurdu. Değerler DevExpress.Utils içindeki yerleşik tema adlarıdır.
/// </summary>
public static class TemaSecenekleri
{
    public static IReadOnlyList<Secenek<string>> Hepsi { get; } = new Secenek<string>[]
    {
        new("Modern (önerilen)", UygulamaTercihleri.VarsayilanTema),
        new("Sade beyaz", "Office 2019 White"),
        new("Renkli başlık", "Office 2019 Colorful"),
        new("Yumuşak", "The Bezier"),
        new("Klasik", "DevExpress Style")
    };

    /// <summary>Kayıtlı tema listedeyse onu, değilse (boş, koyu ya da eski sürümden kalma) varsayılan temayı verir.</summary>
    public static string Gecerli(string? kayitli) =>
        Hepsi.FirstOrDefault(s => string.Equals(s.Deger, kayitli?.Trim(), StringComparison.OrdinalIgnoreCase))?.Deger
        ?? UygulamaTercihleri.VarsayilanTema;
}
