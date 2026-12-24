using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Core.Modeller;

/// <summary>
/// Grid satırlarının ortak atası (kalıtım + generic): kaynak nesneyi ve kimliğini tutar.
/// Türevler yalnızca gridde gösterilecek, biçimlendirilmiş özellikleri ekler; böylece formlar varlık sınıflarını bilmek zorunda kalmaz.
/// </summary>
public interface ISatirModeli
{
    int Id { get; }
}

public abstract class SatirModeli<TKaynak> : ISatirModeli
{
    protected SatirModeli(int id, TKaynak kaynak) { Id = id; Kaynak = kaynak; }

    public int Id { get; }
    public TKaynak Kaynak { get; }
}

public sealed class IlanSatiri : SatirModeli<Ilan>
{
    public IlanSatiri(Ilan i, string? evSahibiAdi = null) : base(i.Id, i)
    {
        Baslik = i.Baslik;
        Tur = Etiketler.Tur(i.Tur);
        Tip = Etiketler.Tip(i.Tip);
        Durum = Etiketler.Durum(i.Durum);
        DurumDeger = i.Durum;
        Fiyat = i.Fiyat;
        Il = i.Il;
        Ilce = i.Ilce;
        Mahalle = i.Mahalle ?? "";
        Konum = string.IsNullOrWhiteSpace(i.Mahalle) ? $"{i.Il} / {i.Ilce}" : $"{i.Il} / {i.Ilce} / {i.Mahalle}";
        OdaSayisi = Bicimlendirici.Oda(i.OdaSayisi);
        M2 = i.M2;
        BinaYasi = i.BinaYasi;
        Goruntulenme = i.GoruntulenmeSayisi;
        FotoSayisi = i.Fotograflar.Count;
        EvSahibiAdi = evSahibiAdi ?? "";
        EvSahibiId = i.EvSahibiId;
        Olusturma = Zaman.YerelDen(i.OlusturmaTarihi);
        Kod = i.HerkeseAcikKod;
    }

    public string Baslik { get; }
    public string Tur { get; }
    public string Tip { get; }
    public string Durum { get; }
    public IlanDurumu DurumDeger { get; }
    public decimal Fiyat { get; }
    public string Il { get; }
    public string Ilce { get; }
    public string Mahalle { get; }
    public string Konum { get; }
    public string OdaSayisi { get; }
    public int? M2 { get; }
    public int? BinaYasi { get; }
    public int Goruntulenme { get; }
    public int FotoSayisi { get; }
    public string EvSahibiAdi { get; }
    public int? EvSahibiId { get; }
    public DateTime Olusturma { get; }
    public string Kod { get; }

    public static List<IlanSatiri> Listele(IEnumerable<Ilan> ilanlar, IReadOnlyDictionary<int, string>? sahipAdlari = null) =>
        ilanlar.Select(i => new IlanSatiri(i, i.EvSahibiId is { } id && sahipAdlari is not null && sahipAdlari.TryGetValue(id, out var ad) ? ad : null)).ToList();
}

public sealed class MusteriSatiri : SatirModeli<Musteri>
{
    public MusteriSatiri(Musteri m) : base(m.Id, m)
    {
        AdSoyad = m.AdSoyad;
        Telefon = m.Telefon ?? "";
        Email = m.Email ?? "";
        ArananTur = m.ArananTur is { } t ? Etiketler.Tur(t) : "Fark etmez";
        if (m.ArananTip is { } tip) ArananTur += " " + Etiketler.Tip(tip).ToLower(Bicimlendirici.Tr);
        Butce = Bicimlendirici.Aralik(m.MinFiyat, m.MaxFiyat);
        Konum = string.Join(" / ", new[] { m.ArananIl, m.ArananIlce }.Where(s => !string.IsNullOrWhiteSpace(s)));
        Oda = Bicimlendirici.Aralik(m.MinOda, m.MaxOda, "oda");
        Alan = Bicimlendirici.Aralik(m.MinM2, m.MaxM2, "m²");
        Kayit = Zaman.YerelDen(m.OlusturmaTarihi);
    }

    public string AdSoyad { get; }
    public string Telefon { get; }
    public string Email { get; }
    public string ArananTur { get; }
    public string Butce { get; }
    public string Konum { get; }
    public string Oda { get; }
    public string Alan { get; }
    public DateTime Kayit { get; }
}

public sealed class EvSahibiSatiri : SatirModeli<EvSahibi>
{
    public EvSahibiSatiri(EvSahibi e) : base(e.Id, e)
    {
        AdSoyad = e.AdSoyad;
        Telefon = e.Telefon ?? "";
        Email = e.Email ?? "";
        Not = e.Not ?? "";
    }

    public string AdSoyad { get; }
    public string Telefon { get; }
    public string Email { get; }
    public string Not { get; }
}

public sealed class RandevuSatiri : SatirModeli<RandevuDto>
{
    public RandevuSatiri(RandevuDto r) : base(r.Id, r)
    {
        IlanId = r.IlanId;
        IlanBaslik = r.IlanBaslik ?? $"İlan #{r.IlanId}";
        TalepEden = r.TalepEdenAd;
        Telefon = r.TalepEdenTelefon;
        Baslangic = Zaman.YerelDen(r.Baslangic);
        Bitis = Zaman.YerelDen(r.Bitis);
        DurumDeger = r.Durum;
        Durum = SuresiGecti ? "Süresi geçti" : Etiketler.RandevuDurum(r.Durum);
        Not = r.Not ?? "";
    }

    public int IlanId { get; }
    public string IlanBaslik { get; }
    public string TalepEden { get; }
    public string Telefon { get; }
    public DateTime Baslangic { get; }
    public DateTime Bitis { get; }
    public string Durum { get; }
    public RandevuDurumu DurumDeger { get; }
    public string Not { get; }

    /// <summary>Gridde gösterilen uyarı metni (ör. "Çakışma"); <see cref="RandevuCakismaBulucu"/> sonucuna göre doldurulur.</summary>
    public string Uyari { get; set; } = "";

    /// <summary>Randevuya kalan süre ("2 gün 3 saat kaldı"); yalnızca onaylı randevularda dolu, her okunuşta güncel hesaplanır.</summary>
    public string Kalan => DurumDeger == RandevuDurumu.Onaylandi ? KalanSure.Metin(Baslangic, DateTime.Now) : "";

    /// <summary>Talep eden kişi kayıtlı bir müşteriye bağlı mı?</summary>
    public bool MusteriKayitli => Kaynak.MusteriId is not null;

    /// <summary>Yalnızca bekleyen randevu onaylanabilir/reddedilebilir.</summary>
    public bool Bekliyor => DurumDeger == RandevuDurumu.Bekliyor && !SuresiGecti;

    /// <summary>Saati geçtiği hâlde yanıtlanmamış talep; artık onaylanamaz.</summary>
    public bool SuresiGecti => DurumDeger == RandevuDurumu.Bekliyor && Bitis <= Zaman.YerelDen(DateTime.UtcNow);

    /// <summary>İptal edilebilir: bekleyen veya onaylı.</summary>
    public bool IptalEdilebilir => DurumDeger is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi;
}

/// <summary>Müşteri-ilan eşleşmesi satırı; Uyum 0-100 (grid'de ilerleme çubuğu).</summary>
public sealed class EslesenIlanSatiri : SatirModeli<EslesenIlan>
{
    public EslesenIlanSatiri(EslesenIlan e) : base(e.Ilan.Id, e)
    {
        Baslik = e.Ilan.Baslik;
        Tur = Etiketler.Tur(e.Ilan.Tur);
        Fiyat = e.Ilan.Fiyat;
        Konum = $"{e.Ilan.Il} / {e.Ilan.Ilce}";
        OdaSayisi = Bicimlendirici.Oda(e.Ilan.OdaSayisi);
        M2 = e.Ilan.M2;
        Uyum = e.Uyum;
    }

    public string Baslik { get; }
    public string Tur { get; }
    public decimal Fiyat { get; }
    public string Konum { get; }
    public string OdaSayisi { get; }
    public int? M2 { get; }
    public int Uyum { get; }
}

/// <summary>Yeni ilan için uyan müşteri satırı.</summary>
public sealed class EslesenMusteriSatiri : SatirModeli<EslesenMusteri>
{
    public EslesenMusteriSatiri(EslesenMusteri e) : base(e.Musteri.Id, e)
    {
        AdSoyad = e.Musteri.AdSoyad;
        Telefon = e.Musteri.Telefon ?? "";
        Butce = Bicimlendirici.Aralik(e.Musteri.MinFiyat, e.Musteri.MaxFiyat);
        Uyum = e.Uyum;
    }

    public string AdSoyad { get; }
    public string Telefon { get; }
    public string Butce { get; }
    public int Uyum { get; }
}

public sealed record GrafikNoktasi(string Etiket, int Deger);

public sealed class IlgiSatiri
{
    public IlgiSatiri(IlanIlgiDto d) { IlanId = d.IlanId; Baslik = d.Baslik; Goruntulenme = d.Goruntulenme; Favori = d.Favori; }
    public int IlanId { get; }
    public string Baslik { get; }
    public int Goruntulenme { get; }
    public int Favori { get; }
}

/// <summary>Panel sayfasının gösterdiği tüm veri: kartlar, 14 günlük grafik, ilgi listesi, bugünkü randevular.</summary>
public sealed class PanelOzeti
{
    public PanelOzeti(PanelDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        BekleyenRandevu = dto.BekleyenRandevuSayisi;
        AktifIlan = dto.AktifIlanSayisi;
        Musteri = dto.MusteriSayisi;
        BugunkuRandevular = dto.BugunkuRandevular.Select(r => new RandevuSatiri(r)).ToList();
        EnCokIlgiGoren = dto.EnCokIlgiGoren.Select(x => new IlgiSatiri(x)).ToList();
        Grafik = dto.SonOnDortGun.Select(g => new GrafikNoktasi(g.Tarih.ToString("dd.MM", Bicimlendirici.Tr), g.Sayi)).ToList();
    }

    public int BekleyenRandevu { get; }
    public int AktifIlan { get; }
    public int Musteri { get; }
    public int BugunRandevuSayisi => BugunkuRandevular.Count;
    public IReadOnlyList<RandevuSatiri> BugunkuRandevular { get; }
    public IReadOnlyList<IlgiSatiri> EnCokIlgiGoren { get; }
    public IReadOnlyList<GrafikNoktasi> Grafik { get; }
    public int ToplamGoruntulenme14Gun => Grafik.Sum(g => g.Deger);
}
