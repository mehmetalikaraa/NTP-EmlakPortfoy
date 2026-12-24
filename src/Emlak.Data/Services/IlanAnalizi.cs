using System.Globalization;
using Emlak.Data.Models;
using Emlak.Shared;

namespace Emlak.Data.Services;

/// <summary>Benzer ilanlara göre fiyat karşılaştırması. Benzer yoksa BenzerSayisi = 0 ve diğer alanlar null.</summary>
/// <param name="Kapsam">Karşılaştırmanın kapsamı: "Kadıköy ilçesi, satılık daire" gibi.</param>
/// <param name="M2BazliMi">Karşılaştırma m² fiyatına göre mi yapıldı (ilanda ve benzerlerde m² varsa evet).</param>
/// <param name="SapmaYuzde">(Fiyat - Beklenen) / Beklenen * 100. Pozitif: ilan benzerlerden pahalı.</param>
public sealed record FiyatKarsilastirmasi(int BenzerSayisi, string Kapsam, bool M2BazliMi, decimal? OrtalamaFiyat,
    decimal? OrtalamaM2Fiyati, decimal? BeklenenFiyat, decimal? SapmaYuzde);

public enum PerformansDurumu { YeniIlan, Saglikli, CokBakilanRandevuYok, AzIlgi, IlgiVarRandevuAz }

/// <summary>İlanın ilgi/randevu göstergeleri.</summary>
public sealed record IlanPerformansi(int Goruntulenme, int Favori, int Randevu, int YasGun, PerformansDurumu Durum, string Yorum);

public sealed record IlanAnalizi(Ilan Ilan, FiyatKarsilastirmasi Fiyat, IlanPerformansi Performans)
{
    /// <summary>İlanın fiyat değişiklikleri, yeniden eskiye (yalnızca kendi ilanında dolu).</summary>
    public IReadOnlyList<FiyatDegisimi> FiyatDegisimleri { get; init; } = Array.Empty<FiyatDegisimi>();

    /// <summary>Kural tabanlı, yapay zekasız okunabilir özet (arayüzde her zaman gösterilir).</summary>
    public string Ozet => IlanAnalizci.OzetMetni(this);
}

/// <summary>Saf hesaplama: veritabanına dokunmaz, test edilebilir.</summary>
public static class IlanAnalizci
{
    /// <summary>Anlamlı bir karşılaştırma için en az benzer ilan sayısı.</summary>
    public const int MinBenzer = 3;
    public const int CokBakilanEsigi = 30;
    public const int AzIlgiEsigi = 10;
    public const int AzIlgiYasGun = 14;
    public const decimal PahaliEsigi = 10m;
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static IlanAnalizi Analiz(Ilan ilan, IEnumerable<Ilan> digerAktifIlanlar, int goruntulenme, int favori, int randevu, DateTime simdiUtc)
    {
        var fiyat = Karsilastir(ilan, digerAktifIlanlar);
        var yas = Math.Max(0, (int)(simdiUtc - ilan.OlusturmaTarihi).TotalDays);
        return new IlanAnalizi(ilan, fiyat, Performans(goruntulenme, favori, randevu, yas, fiyat.SapmaYuzde));
    }

    public static FiyatKarsilastirmasi Karsilastir(Ilan ilan, IEnumerable<Ilan> digerleri)
    {
        var havuz = digerleri.Where(d => d.Id != ilan.Id && d.Durum == IlanDurumu.Aktif && d.Tur == ilan.Tur && d.Tip == ilan.Tip && d.Fiyat > 0).ToList();
        var ilce = havuz.Where(d => EslestirmeServisi.AyniMi(d.Il, ilan.Il) && EslestirmeServisi.AyniMi(d.Ilce, ilan.Ilce)).ToList();
        var il = havuz.Where(d => EslestirmeServisi.AyniMi(d.Il, ilan.Il)).ToList();

        var tip = $"{(ilan.Tur == IlanTuru.Satilik ? "satılık" : "kiralık")} {ilan.Tip.ToString().ToLower(Tr).Replace("isyeri", "işyeri")}";
        List<Ilan> secilen; string kapsam;
        if (ilce.Count >= MinBenzer) { secilen = ilce; kapsam = $"{ilan.Ilce} ilçesi, {tip}"; }
        else if (il.Count >= MinBenzer) { secilen = il; kapsam = $"{ilan.Il} ili geneli, {tip} (ilçede yeterli benzer ilan yok)"; }
        else return new FiyatKarsilastirmasi(il.Count, $"{ilan.Ilce}/{ilan.Il}, {tip}", false, null, null, null, null);

        var m2li = secilen.Where(d => d.M2 is > 0).ToList();
        var m2Bazli = ilan.M2 is > 0 && m2li.Count >= MinBenzer;
        decimal ort = Math.Round(secilen.Average(d => d.Fiyat), 0);
        decimal? m2Ort = m2li.Count > 0 ? Math.Round(m2li.Average(d => d.Fiyat / d.M2!.Value), 0) : null;
        decimal beklenen = m2Bazli ? Math.Round(m2Ort!.Value * ilan.M2!.Value, 0) : ort;
        decimal? sapma = beklenen > 0 ? Math.Round((ilan.Fiyat - beklenen) / beklenen * 100, 1) : null;
        return new FiyatKarsilastirmasi(secilen.Count, kapsam, m2Bazli, ort, m2Ort, beklenen, sapma);
    }

    public static IlanPerformansi Performans(int goruntulenme, int favori, int randevu, int yasGun, decimal? fiyatSapmasi)
    {
        var pahali = fiyatSapmasi >= PahaliEsigi;
        PerformansDurumu durum; string yorum;
        if (goruntulenme >= CokBakilanEsigi && randevu == 0)
        {
            durum = PerformansDurumu.CokBakilanRandevuYok;
            yorum = $"{goruntulenme} kişi baktı ama hiç randevu alınmadı. " + (pahali
                ? "Fiyat benzerlerin üstünde; en olası neden fiyatın yüksek olması."
                : "Fiyat benzerlerle uyumlu görünüyor; fotoğraflara, açıklamaya ve konum bilgisine bakmak ya da randevu saatlerini genişletmek faydalı olabilir.");
        }
        else if (goruntulenme < AzIlgiEsigi && yasGun >= AzIlgiYasGun)
        {
            durum = PerformansDurumu.AzIlgi;
            yorum = $"{yasGun} gündür yayında ama yalnızca {goruntulenme} görüntülenme var. İlan yeterince görünmüyor olabilir: başlık, fotoğraf ve açıklamayı gözden geçirin.";
        }
        else if (goruntulenme >= AzIlgiEsigi && randevu == 0 && favori > 0)
        {
            durum = PerformansDurumu.IlgiVarRandevuAz;
            yorum = $"{favori} kişi favorilere ekledi ama randevu yok. İlgi var; ziyaretçiyi randevuya yönlendirmek için arayıp bilgi vermek işe yarayabilir" + (pahali ? "; fiyat da benzerlerden yüksek." : ".");
        }
        else if (yasGun < 3 && goruntulenme < AzIlgiEsigi)
        {
            durum = PerformansDurumu.YeniIlan;
            yorum = "İlan henüz yeni; yorum için birkaç gün beklemek daha sağlıklı.";
        }
        else
        {
            durum = PerformansDurumu.Saglikli;
            yorum = randevu > 0
                ? $"{goruntulenme} görüntülenme, {randevu} randevu: ilan ilgi görüyor."
                : $"{goruntulenme} görüntülenme var, randevu henüz yok ama uyarı gerektiren bir durum görünmüyor.";
        }
        return new IlanPerformansi(goruntulenme, favori, randevu, yasGun, durum, yorum);
    }

    private static string N(decimal? d) => d?.ToString("N0", Tr) ?? "-";

    public static string OzetMetni(IlanAnalizi a)
    {
        var f = a.Fiyat;
        string fiyatSatiri;
        if (f.BeklenenFiyat is null)
            fiyatSatiri = $"Fiyat karşılaştırması için yeterli benzer ilan yok (en az {MinBenzer} gerekir; bulunan: {f.BenzerSayisi}).";
        else
        {
            var yon = f.SapmaYuzde switch { > 3m => $"%{f.SapmaYuzde?.ToString("0.#", Tr)} pahalı", < -3m => $"%{(-f.SapmaYuzde)?.ToString("0.#", Tr)} ucuz", _ => "piyasa ortalamasında" };
            fiyatSatiri = $"{f.Kapsam}: {f.BenzerSayisi} benzer ilanın ortalaması {N(f.OrtalamaFiyat)} ₺" +
                (f.M2BazliMi ? $" (ortalama m² fiyatı {N(f.OrtalamaM2Fiyati)} ₺; bu ilanın m²'sine göre beklenen {N(f.BeklenenFiyat)} ₺)" : "") +
                $". Bu ilan {N(a.Ilan.Fiyat)} ₺ ile {yon}. Karar sizin: fiyat tek başına her şeyi açıklamaz (kat, yaş, cephe gibi farklar olabilir).";
        }
        if (a.FiyatDegisimleri.Count > 0)
        {
            var son = a.FiyatDegisimleri[0];
            var yuzde = FiyatKurallari.Yuzde(son.EskiFiyat, son.YeniFiyat);
            fiyatSatiri += Environment.NewLine + Environment.NewLine + $"Fiyat {a.FiyatDegisimleri.Count} kez değişti. Son değişiklik {Zaman.YerelDen(son.Tarih):dd.MM.yyyy}: " +
                $"{N(son.EskiFiyat)} ₺ yerine {N(son.YeniFiyat)} ₺ (%{Math.Abs(yuzde)} {(son.YeniFiyat < son.EskiFiyat ? "düşüş" : "artış")}).";
        }
        return fiyatSatiri + Environment.NewLine + Environment.NewLine + a.Performans.Yorum;
    }
}
