using System.Text.RegularExpressions;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Core.Modeller;

/// <summary>Düzenleme formlarının model sözleşmesi: ekrandaki değerleri doğrular.</summary>
public interface IDuzenlemeModeli
{
    /// <summary>Kayıttan önce kullanıcıya gösterilecek Türkçe hata mesajları; boşsa geçerli.</summary>
    IReadOnlyList<string> Dogrula();
}

/// <summary>Ekran değerlerini tutan modelin soyut atası; DTO üretimini türevler yapar.</summary>
public abstract class DuzenlemeModeli<TDto> : IDuzenlemeModeli
{
    /// <summary>Yeni kayıtta null.</summary>
    public int? Id { get; set; }

    public bool YeniKayit => Id is null;

    public abstract IReadOnlyList<string> Dogrula();
    public abstract TDto DtoOlustur();

    protected static string? Kirp(string? s) => GirdiAyristirici.Bos(s);
    protected static bool EpostaGecerli(string? s) =>
        string.IsNullOrWhiteSpace(s) || Regex.IsMatch(s.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
}

public sealed class IlanDuzenlemeModeli : DuzenlemeModeli<IlanKaydetDto>
{
    public string Baslik { get; set; } = "";
    public string? Aciklama { get; set; }
    public IlanTuru Tur { get; set; } = IlanTuru.Satilik;
    public IlanTipi Tip { get; set; } = IlanTipi.Daire;
    public decimal Fiyat { get; set; }
    public string Il { get; set; } = "";
    public string Ilce { get; set; } = "";
    public string? Mahalle { get; set; }
    public string? OdaSayisi { get; set; }
    public int? M2 { get; set; }
    public int? BinaYasi { get; set; }
    public int? Kat { get; set; }
    public IlanDurumu Durum { get; set; } = IlanDurumu.Aktif;
    public int? EvSahibiId { get; set; }
    /// <summary>Haritadan seçilen konum (ikisi birlikte dolu ya da boş).</summary>
    public double? Enlem { get; set; }
    public double? Boylam { get; set; }
    /// <summary>Düzenlemeye başlandığında kaydın sürümü; arada başka yerden değiştirildiyse kayıt reddedilir.</summary>
    public DateTime? BilinenGuncelleme { get; set; }

    public static IlanDuzenlemeModeli Ilandan(Ilan i) => new()
    {
        Id = i.Id, Baslik = i.Baslik, Aciklama = i.Aciklama, Tur = i.Tur, Tip = i.Tip, Fiyat = i.Fiyat, Il = i.Il, Ilce = i.Ilce,
        Mahalle = i.Mahalle, OdaSayisi = i.OdaSayisi, M2 = i.M2, BinaYasi = i.BinaYasi, Kat = i.Kat, Durum = i.Durum, EvSahibiId = i.EvSahibiId,
        Enlem = i.Enlem, Boylam = i.Boylam, BilinenGuncelleme = i.GuncellemeTarihi
    };

    /// <summary>AI açıklaması gibi işlemler için, henüz kaydedilmemiş değerlerden geçici Ilan nesnesi.</summary>
    public Ilan GeciciIlan() => new()
    {
        Id = Id ?? 0, Baslik = Baslik.Trim(), Aciklama = Aciklama, Tur = Tur, Tip = Tip, Fiyat = Fiyat, Il = Il.Trim(), Ilce = Ilce.Trim(),
        Mahalle = Kirp(Mahalle), OdaSayisi = Kirp(OdaSayisi), Oda = IlanKodUretici.OdaToplam(Kirp(OdaSayisi)), M2 = M2, BinaYasi = BinaYasi,
        Kat = Kat, Durum = Durum, EvSahibiId = EvSahibiId, Enlem = Enlem, Boylam = Boylam
    };

    public override IReadOnlyList<string> Dogrula()
    {
        var h = new List<string>();
        if (string.IsNullOrWhiteSpace(Baslik)) h.Add("Başlık gerekli.");
        else if (Baslik.Trim().Length > 200) h.Add("Başlık en fazla 200 karakter olabilir.");
        if (Fiyat <= 0) h.Add("Fiyat 0'dan büyük olmalı.");
        if (string.IsNullOrWhiteSpace(Il)) h.Add("İl gerekli.");
        if (string.IsNullOrWhiteSpace(Ilce)) h.Add("İlçe gerekli.");
        if (!string.IsNullOrWhiteSpace(OdaSayisi) && !Regex.IsMatch(OdaSayisi.Replace(" ", ""), @"^\d{1,2}(\+\d{1,2})?$"))
            h.Add("Oda sayısı '3+1' biçiminde olmalı.");
        if (M2 is { } m && m is < 1 or > 1_000_000) h.Add("Metrekare 1 ile 1.000.000 arasında olmalı.");
        if (BinaYasi is { } y && y is < 0 or > 500) h.Add("Bina yaşı 0 ile 500 arasında olmalı.");
        if (Kat is { } k && k is < -5 or > 200) h.Add("Kat -5 ile 200 arasında olmalı.");
        if (Enlem.HasValue != Boylam.HasValue) h.Add("Konumun enlem ve boylamı birlikte girilmeli.");
        if (Enlem is { } en && en is < -90 or > 90) h.Add("Enlem -90 ile 90 arasında olmalı.");
        if (Boylam is { } bo && bo is < -180 or > 180) h.Add("Boylam -180 ile 180 arasında olmalı.");
        return h;
    }

    public override IlanKaydetDto DtoOlustur() => new()
    {
        Baslik = Baslik.Trim(), Aciklama = Kirp(Aciklama), Tur = Tur, Tip = Tip, Fiyat = Fiyat, Il = Il.Trim(), Ilce = Ilce.Trim(),
        Mahalle = Kirp(Mahalle), OdaSayisi = Kirp(OdaSayisi)?.Replace(" ", ""), M2 = M2, BinaYasi = BinaYasi, Kat = Kat,
        Durum = Durum, EvSahibiId = EvSahibiId, Enlem = Enlem, Boylam = Boylam, BilinenGuncelleme = BilinenGuncelleme
    };
}

public sealed class MusteriDuzenlemeModeli : DuzenlemeModeli<MusteriDto>
{
    public string AdSoyad { get; set; } = "";
    public string? Telefon { get; set; }
    public string? Email { get; set; }
    public string? Not { get; set; }
    public IlanTuru? ArananTur { get; set; }
    public IlanTipi? ArananTip { get; set; }
    public decimal? MinFiyat { get; set; }
    public decimal? MaxFiyat { get; set; }
    public string? ArananIl { get; set; }
    public string? ArananIlce { get; set; }
    public int? MinOda { get; set; }
    public int? MaxOda { get; set; }
    public int? MinM2 { get; set; }
    public int? MaxM2 { get; set; }

    public static MusteriDuzenlemeModeli Musteriden(Musteri m) => new()
    {
        Id = m.Id, AdSoyad = m.AdSoyad, Telefon = m.Telefon, Email = m.Email, Not = m.Not, ArananTur = m.ArananTur, ArananTip = m.ArananTip,
        MinFiyat = m.MinFiyat, MaxFiyat = m.MaxFiyat, ArananIl = m.ArananIl, ArananIlce = m.ArananIlce,
        MinOda = m.MinOda, MaxOda = m.MaxOda, MinM2 = m.MinM2, MaxM2 = m.MaxM2
    };

    public override IReadOnlyList<string> Dogrula()
    {
        var h = new List<string>();
        if (string.IsNullOrWhiteSpace(AdSoyad)) h.Add("Ad soyad gerekli.");
        if (!EpostaGecerli(Email)) h.Add("E-posta geçersiz.");
        if (MinFiyat < 0 || MaxFiyat < 0) h.Add("Fiyat negatif olamaz.");
        if (MinFiyat is { } a && MaxFiyat is { } b && a > b) h.Add("En düşük fiyat, en yüksek fiyattan büyük olamaz.");
        if (MinOda is { } oa && MaxOda is { } ob && oa > ob) h.Add("En az oda, en çok odadan büyük olamaz.");
        if (MinM2 is { } ma && MaxM2 is { } mb && ma > mb) h.Add("En az m², en çok m²'den büyük olamaz.");
        return h;
    }

    public override MusteriDto DtoOlustur() => new()
    {
        Id = Id ?? 0, AdSoyad = AdSoyad.Trim(), Telefon = Kirp(Telefon), Email = Kirp(Email), Not = Kirp(Not), ArananTur = ArananTur, ArananTip = ArananTip,
        MinFiyat = MinFiyat, MaxFiyat = MaxFiyat, ArananIl = Kirp(ArananIl), ArananIlce = Kirp(ArananIlce),
        MinOda = MinOda, MaxOda = MaxOda, MinM2 = MinM2, MaxM2 = MaxM2
    };
}

public sealed class EvSahibiDuzenlemeModeli : DuzenlemeModeli<EvSahibiDto>
{
    public string AdSoyad { get; set; } = "";
    public string? Telefon { get; set; }
    public string? Email { get; set; }
    public string? Not { get; set; }

    public static EvSahibiDuzenlemeModeli Sahipten(EvSahibi e) => new()
    {
        Id = e.Id, AdSoyad = e.AdSoyad, Telefon = e.Telefon, Email = e.Email, Not = e.Not
    };

    public override IReadOnlyList<string> Dogrula()
    {
        var h = new List<string>();
        if (string.IsNullOrWhiteSpace(AdSoyad)) h.Add("Ad soyad gerekli.");
        if (!EpostaGecerli(Email)) h.Add("E-posta geçersiz.");
        return h;
    }

    public override EvSahibiDto DtoOlustur() => new()
    {
        Id = Id ?? 0, AdSoyad = AdSoyad.Trim(), Telefon = Kirp(Telefon), Email = Kirp(Email), Not = Kirp(Not)
    };
}

/// <summary>Emlakçının elle randevu ekleme penceresi için model (yerel tarih+saat girilir, UTC'ye çevrilir).</summary>
public sealed class RandevuEklemeModeli : DuzenlemeModeli<RandevuEkleDto>
{
    public int IlanId { get; set; }
    public int? MusteriId { get; set; }
    public string TalepEdenAd { get; set; } = "";
    public string TalepEdenTelefon { get; set; } = "";
    public DateOnly Tarih { get; set; } = Zaman.YerelTarih(DateTime.UtcNow);
    public TimeOnly Saat { get; set; } = new(10, 0);
    public int SureDakika { get; set; } = 30;
    public string? Not { get; set; }

    public override IReadOnlyList<string> Dogrula()
    {
        var h = new List<string>();
        if (IlanId <= 0) h.Add("Bir ilan seçin.");
        if (string.IsNullOrWhiteSpace(TalepEdenAd)) h.Add("Ad gerekli.");
        if (string.IsNullOrWhiteSpace(TalepEdenTelefon)) h.Add("Telefon gerekli.");
        if (SureDakika is < 5 or > 480) h.Add("Süre 5 ile 480 dakika arasında olmalı.");
        return h;
    }

    public override RandevuEkleDto DtoOlustur()
    {
        var bas = Zaman.UtcYap(Tarih, Saat);
        return new RandevuEkleDto
        {
            IlanId = IlanId, MusteriId = MusteriId, TalepEdenAd = TalepEdenAd.Trim(), TalepEdenTelefon = TalepEdenTelefon.Trim(),
            Baslangic = bas, Bitis = bas.AddMinutes(SureDakika), Not = Kirp(Not)
        };
    }
}
