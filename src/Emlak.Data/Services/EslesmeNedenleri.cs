using System.Globalization;
using Emlak.Data.Models;
using Emlak.Shared;

namespace Emlak.Data.Services;

/// <summary>Bir müşteri-ilan eşleşmesinin insan okuyabilir gerekçesi (kural tabanlı; yapay zeka anahtarı gerekmez).</summary>
/// <param name="Olumlu">Uyan noktalar.</param>
/// <param name="Eksik">Uymayan veya sınırda kalan noktalar.</param>
public sealed record EslesmeNedenleri(IReadOnlyList<string> Olumlu, IReadOnlyList<string> Eksik)
{
    /// <summary>Tek satırlık özet: "Bütçe uygun; Kadıköy uyuyor | Eksik: 1 oda fazla".</summary>
    public string Ozet =>
        string.Join("; ", Olumlu) + (Eksik.Count > 0 ? (Olumlu.Count > 0 ? " | " : "") + "Eksik: " + string.Join("; ", Eksik) : "");
}

public static class EslesmeAciklayici
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static EslesmeNedenleri Acikla(Musteri m, Ilan i)
    {
        var olumlu = new List<string>();
        var eksik = new List<string>();

        // Tip (uyuşmayan ilan zaten listeye girmez)
        if (m.ArananTip is { } tip && tip == i.Tip) olumlu.Add("istediği emlak tipi");

        // Fiyat
        if (m.MinFiyat is null && m.MaxFiyat is null) { /* kriter yok */ }
        else if (m.MaxFiyat is { } mx && i.Fiyat > mx)
        {
            var oran = (i.Fiyat - mx) / mx;
            eksik.Add($"fiyat bütçenin %{oran * 100:0} üstünde ({Para(i.Fiyat)} / en çok {Para(mx)})");
        }
        else if (m.MinFiyat is { } mn && i.Fiyat < mn) eksik.Add($"fiyat alt bütçenin altında ({Para(i.Fiyat)})");
        else olumlu.Add(m.MaxFiyat is { } mx2 && mx2 > 0 && i.Fiyat <= mx2 * 0.9m
            ? $"bütçenin altında ({Para(i.Fiyat)}, %{(mx2 - i.Fiyat) / mx2 * 100:0} pay var)"
            : $"bütçeye uygun ({Para(i.Fiyat)})");

        // Konum
        if (!string.IsNullOrWhiteSpace(m.ArananIl) || !string.IsNullOrWhiteSpace(m.ArananIlce))
        {
            var oran = EslestirmeServisi.KonumOrani(m, i);
            var ad = $"{i.Ilce}/{i.Il}";
            if (oran >= 1) olumlu.Add($"istediği bölgede ({ad})");
            else if (oran > 0) eksik.Add($"aynı ilde ama farklı ilçe ({ad}, aranan {m.ArananIlce})");
            else eksik.Add($"farklı bölge ({ad})");
        }

        // Oda
        if (m.MinOda is not null || m.MaxOda is not null)
        {
            var oran = EslestirmeServisi.OdaOrani(i.Oda, m.MinOda, m.MaxOda);
            var istenen = AralikMetni(m.MinOda, m.MaxOda);
            if (oran >= 1) olumlu.Add($"oda sayısı uygun ({i.Oda})");
            else if (i.Oda is null) eksik.Add("oda sayısı ilanda belirtilmemiş");
            else eksik.Add($"oda sayısı {i.Oda}, aranan {istenen}");
        }

        // m2
        if (m.MinM2 is not null || m.MaxM2 is not null)
        {
            var oran = EslestirmeServisi.AralikOrani(i.M2, m.MinM2, m.MaxM2);
            if (oran >= 1) olumlu.Add($"metrekare uygun ({i.M2} m²)");
            else if (i.M2 is null) eksik.Add("metrekare ilanda belirtilmemiş");
            else eksik.Add($"{i.M2} m², aranan {AralikMetni(m.MinM2, m.MaxM2)} m²");
        }

        if (olumlu.Count == 0 && eksik.Count == 0) olumlu.Add("müşterinin girilmiş bir kriteri yok, tür uyuyor");
        return new EslesmeNedenleri(olumlu, eksik);
    }

    private static string Para(decimal d) => d.ToString("N0", Tr) + " ₺";

    private static string AralikMetni(int? min, int? max) => (min, max) switch
    {
        ({ } a, { } b) when a == b => a.ToString(),
        ({ } a, { } b) => $"{a}-{b}",
        ({ } a, null) => $"en az {a}",
        (null, { } b) => $"en çok {b}",
        _ => "-"
    };
}
