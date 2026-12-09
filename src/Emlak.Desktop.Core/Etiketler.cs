using System.Globalization;
using Emlak.Shared;

namespace Emlak.Desktop.Core;

public record Secenek<T>(string Etiket, T Deger)
{
    public override string ToString() => Etiket;
}

/// <summary>Enum değerlerinin Türkçe gösterimleri ve seçenek listeleri; metin ayrıştırma yardımcıları.</summary>
public static class Etiketler
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static string Tur(IlanTuru t) => t == IlanTuru.Satilik ? "Satılık" : "Kiralık";
    public static string Tip(IlanTipi t) => t switch { IlanTipi.Daire => "Daire", IlanTipi.Villa => "Villa", IlanTipi.Arsa => "Arsa", _ => "İşyeri" };
    public static string Durum(IlanDurumu d) => d switch { IlanDurumu.Aktif => "Aktif", IlanDurumu.Satildi => "Satıldı", IlanDurumu.Kiralandi => "Kiralandı", _ => "Pasif" };
    public static string RandevuDurum(RandevuDurumu d) => d switch { RandevuDurumu.Bekliyor => "Bekliyor", RandevuDurumu.Onaylandi => "Onaylandı", RandevuDurumu.Reddedildi => "Reddedildi", _ => "İptal" };
    public static readonly string[] GunAdlari = { "Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi" };

    public static string Para(decimal d) => d.ToString("N0", Tr) + " ₺";

    public static List<Secenek<IlanTuru>> Turler() => Enum.GetValues<IlanTuru>().Select(x => new Secenek<IlanTuru>(Tur(x), x)).ToList();
    public static List<Secenek<IlanTipi>> Tipler() => Enum.GetValues<IlanTipi>().Select(x => new Secenek<IlanTipi>(Tip(x), x)).ToList();
    public static List<Secenek<IlanDurumu>> Durumlar() => Enum.GetValues<IlanDurumu>().Select(x => new Secenek<IlanDurumu>(Durum(x), x)).ToList();

    public static List<Secenek<IlanTuru?>> TurFiltreleri() => new[] { new Secenek<IlanTuru?>("Hepsi", null) }.Concat(Enum.GetValues<IlanTuru>().Select(x => new Secenek<IlanTuru?>(Tur(x), x))).ToList();
    public static List<Secenek<IlanTipi?>> TipFiltreleri() => new[] { new Secenek<IlanTipi?>("Hepsi", null) }.Concat(Enum.GetValues<IlanTipi>().Select(x => new Secenek<IlanTipi?>(Tip(x), x))).ToList();
    public static List<Secenek<IlanDurumu?>> DurumFiltreleri() => new[] { new Secenek<IlanDurumu?>("Hepsi", null) }.Concat(Enum.GetValues<IlanDurumu>().Select(x => new Secenek<IlanDurumu?>(Durum(x), x))).ToList();
    public static List<Secenek<RandevuDurumu?>> RandevuDurumFiltreleri() => new[] { new Secenek<RandevuDurumu?>("Hepsi", null) }.Concat(Enum.GetValues<RandevuDurumu>().Select(x => new Secenek<RandevuDurumu?>(RandevuDurum(x), x))).ToList();
    public static List<Secenek<int>> Gunler() => new[] { 1, 2, 3, 4, 5, 6, 0 }.Select(g => new Secenek<int>(GunAdlari[g], g)).ToList();

    public static string ApiAdi(Enum e) { var s = e.ToString(); return char.ToLowerInvariant(s[0]) + s[1..]; }

    /// <summary>Boş metin -> null. Geçersizse FormHatasi.</summary>
    public static decimal? Ondalik(string? metin, string alan)
    {
        if (string.IsNullOrWhiteSpace(metin)) return null;
        var s = metin.Trim().Replace("₺", "").Trim();
        if (decimal.TryParse(s, NumberStyles.Number, Tr, out var v)) return v;
        throw new FormHatasi($"{alan} geçerli bir sayı olmalı.");
    }

    public static int? Tamsayi(string? metin, string alan)
    {
        if (string.IsNullOrWhiteSpace(metin)) return null;
        if (int.TryParse(metin.Trim(), NumberStyles.Integer, Tr, out var v)) return v;
        throw new FormHatasi($"{alan} geçerli bir tam sayı olmalı.");
    }

    public static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public static TimeOnly Saat(string? metin, string alan)
    {
        if (TimeOnly.TryParseExact(metin?.Trim(), new[] { "HH:mm", "H:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return t;
        throw new FormHatasi($"{alan} 'SS:DD' biçiminde olmalı (örn. 09:30).");
    }
}

/// <summary>Kullanıcıya gösterilecek form doğrulama hatası.</summary>
public class FormHatasi : Exception { public FormHatasi(string mesaj) : base(mesaj) { } }
