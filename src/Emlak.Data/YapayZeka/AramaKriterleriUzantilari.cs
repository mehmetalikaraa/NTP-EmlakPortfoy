using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Shared;

namespace Emlak.Data.YapayZeka;

public static class AramaKriterleriUzantilari
{
    /// <summary>
    /// IlanFiltre oda ve m2 alanlarını desteklemediği için yalnızca tür, tip, il, ilçe ve fiyat aktarılır;
    /// oda/m2 için <see cref="OdaVeM2Uyar"/> ile sonuç kümesi bellekte süzülebilir.
    /// </summary>
    public static IlanFiltre ToIlanFiltre(this AramaKriterleri k) => new()
    {
        Tur = TurCoz(k.Tur),
        Tip = TipCoz(k.Tip),
        Il = k.Il,
        Ilce = k.Ilce,
        MinFiyat = k.MinFiyat,
        MaxFiyat = k.MaxFiyat
    };

    /// <summary>İlan oda ve m2 kriterlerine uyuyor mu (IlanFiltre'nin karşılamadığı kısım). Bilinmeyen değer elenmez.</summary>
    public static bool OdaVeM2Uyar(this AramaKriterleri k, Ilan ilan) =>
        (k.MinOda is null || ilan.Oda is null || ilan.Oda >= k.MinOda) &&
        (k.MaxOda is null || ilan.Oda is null || ilan.Oda <= k.MaxOda) &&
        (k.MinM2 is null || ilan.M2 is null || ilan.M2 >= k.MinM2) &&
        (k.MaxM2 is null || ilan.M2 is null || ilan.M2 <= k.MaxM2);

    /// <summary>Kriterleri müşterinin aranan alanlarına yazar (null olmayan her kriter mevcut değerin üstüne yazılır).</summary>
    public static Musteri MusteriyeUygula(this AramaKriterleri k, Musteri musteri)
    {
        ArgumentNullException.ThrowIfNull(musteri);
        if (TurCoz(k.Tur) is { } tur) musteri.ArananTur = tur;
        if (TipCoz(k.Tip) is { } tip) musteri.ArananTip = tip;
        if (k.MinFiyat is not null) musteri.MinFiyat = k.MinFiyat;
        if (k.MaxFiyat is not null) musteri.MaxFiyat = k.MaxFiyat;
        if (k.Il is not null) musteri.ArananIl = k.Il;
        if (k.Ilce is not null) musteri.ArananIlce = k.Ilce;
        if (k.MinOda is not null) musteri.MinOda = k.MinOda;
        if (k.MaxOda is not null) musteri.MaxOda = k.MaxOda;
        if (k.MinM2 is not null) musteri.MinM2 = k.MinM2;
        if (k.MaxM2 is not null) musteri.MaxM2 = k.MaxM2;
        return musteri;
    }

    private static IlanTuru? TurCoz(string? s) => YapayZekaServisi.NormalizeTur(s) switch
    { "satilik" => IlanTuru.Satilik, "kiralik" => IlanTuru.Kiralik, _ => null };

    private static IlanTipi? TipCoz(string? s) => YapayZekaServisi.NormalizeTip(s) switch
    {
        "daire" => IlanTipi.Daire, "villa" => IlanTipi.Villa, "arsa" => IlanTipi.Arsa, "isyeri" => IlanTipi.Isyeri, _ => null
    };
}
