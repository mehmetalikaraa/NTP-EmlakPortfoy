using Emlak.Shared;

namespace Emlak.WinForms.Core.Bicim;

/// <summary>Açılır listelerde ve filtrelerde kullanılan (etiket, değer) çifti. Generic kayıt; ToString etiketi verir.</summary>
public sealed record Secenek<T>(string Etiket, T Deger)
{
    public override string ToString() => Etiket;
}

/// <summary>Enum değerlerinin Türkçe gösterimleri ve seçenek listeleri.</summary>
public static class Etiketler
{
    public static string Tur(IlanTuru t) => t == IlanTuru.Satilik ? "Satılık" : "Kiralık";

    public static string Tip(IlanTipi t) => t switch
    {
        IlanTipi.Daire => "Daire",
        IlanTipi.Villa => "Villa",
        IlanTipi.Arsa => "Arsa",
        _ => "İşyeri"
    };

    public static string Durum(IlanDurumu d) => d switch
    {
        IlanDurumu.Aktif => "Aktif",
        IlanDurumu.Satildi => "Satıldı",
        IlanDurumu.Kiralandi => "Kiralandı",
        _ => "Pasif"
    };

    public static string RandevuDurum(RandevuDurumu d) => d switch
    {
        RandevuDurumu.Bekliyor => "Bekliyor",
        RandevuDurumu.Onaylandi => "Onaylandı",
        RandevuDurumu.Reddedildi => "Reddedildi",
        _ => "İptal"
    };

    public static List<Secenek<IlanTuru>> Turler() =>
        Enum.GetValues<IlanTuru>().Select(x => new Secenek<IlanTuru>(Tur(x), x)).ToList();

    public static List<Secenek<IlanTipi>> Tipler() =>
        Enum.GetValues<IlanTipi>().Select(x => new Secenek<IlanTipi>(Tip(x), x)).ToList();

    public static List<Secenek<IlanDurumu>> Durumlar() =>
        Enum.GetValues<IlanDurumu>().Select(x => new Secenek<IlanDurumu>(Durum(x), x)).ToList();

    /// <summary>"Hepsi" (null) + enum değerleri; filtre kutuları için.</summary>
    public static List<Secenek<IlanTuru?>> TurFiltreleri() =>
        Filtre(Enum.GetValues<IlanTuru>(), Tur);

    public static List<Secenek<IlanDurumu?>> DurumFiltreleri() =>
        Filtre(Enum.GetValues<IlanDurumu>(), Durum);

    public static List<Secenek<RandevuDurumu?>> RandevuDurumFiltreleri() =>
        Filtre(Enum.GetValues<RandevuDurumu>(), RandevuDurum);

    /// <summary>Genel yardımcı: boş seçenek + her enum değeri için etiket (generic kısıt: struct).</summary>
    private static List<Secenek<T?>> Filtre<T>(IEnumerable<T> degerler, Func<T, string> etiket) where T : struct, Enum
    {
        var liste = new List<Secenek<T?>> { new("Hepsi", null) };
        liste.AddRange(degerler.Select(d => new Secenek<T?>(etiket(d), d)));
        return liste;
    }
}
