using Emlak.Data.Models;
using Emlak.Shared;

namespace Emlak.Data.Services;

/// <summary>Varlık &lt;-&gt; DTO dönüşümleri (API ve masaüstü ortak kullanır).</summary>
public static class DtoEslemeleri
{
    public static IlanDto ToDto(this Ilan i) => new(
        i.Id, i.Baslik, i.Aciklama, i.Tur, i.Tip, i.Fiyat, i.Il, i.Ilce, i.Mahalle, i.OdaSayisi, i.Oda, i.M2, i.BinaYasi, i.Kat,
        i.Durum, i.EvSahibiId, i.OlusturmaTarihi, i.GuncellemeTarihi, i.HerkeseAcikKod, i.GoruntulenmeSayisi,
        i.Fotograflar.OrderBy(f => f.Sira).ThenBy(f => f.Id).Select(f => new FotografDto(f.Id, FotoUrl(f.DosyaYolu), f.Sira)).ToList(),
        i.Enlem, i.Boylam, i.EmlakciId, i.Emlakci?.AdSoyad, i.Emlakci?.Telefon);

    public static string FotoUrl(string yol) => "/foto/" + yol.Replace('\\', '/');

    public static MusteriDto ToDto(this Musteri m) => new()
    {
        Id = m.Id, AdSoyad = m.AdSoyad, Telefon = m.Telefon, Email = m.Email, Not = m.Not, ArananTur = m.ArananTur, ArananTip = m.ArananTip,
        MinFiyat = m.MinFiyat, MaxFiyat = m.MaxFiyat, ArananIl = m.ArananIl, ArananIlce = m.ArananIlce,
        MinOda = m.MinOda, MaxOda = m.MaxOda, MinM2 = m.MinM2, MaxM2 = m.MaxM2, OlusturmaTarihi = m.OlusturmaTarihi
    };

    public static void Uygula(this Musteri m, MusteriDto d)
    {
        m.AdSoyad = d.AdSoyad.Trim(); m.Telefon = d.Telefon; m.Email = d.Email; m.Not = d.Not; m.ArananTur = d.ArananTur; m.ArananTip = d.ArananTip;
        m.MinFiyat = d.MinFiyat; m.MaxFiyat = d.MaxFiyat; m.ArananIl = d.ArananIl; m.ArananIlce = d.ArananIlce;
        m.MinOda = d.MinOda; m.MaxOda = d.MaxOda; m.MinM2 = d.MinM2; m.MaxM2 = d.MaxM2;
    }

    public static EvSahibiDto ToDto(this EvSahibi x) => new() { Id = x.Id, AdSoyad = x.AdSoyad, Telefon = x.Telefon, Email = x.Email, Not = x.Not };

    public static FiyatDegisimiDto ToDto(this FiyatDegisimi f) => new(f.EskiFiyat, f.YeniFiyat, DateTime.SpecifyKind(f.Tarih, DateTimeKind.Utc));

    public static RandevuDto ToDto(this Randevu r) => new(
        r.Id, r.IlanId, r.Ilan?.Baslik, r.MusteriId, r.TalepEdenAd, r.TalepEdenTelefon,
        DateTime.SpecifyKind(r.Baslangic, DateTimeKind.Utc), DateTime.SpecifyKind(r.Bitis, DateTimeKind.Utc), r.Durum, r.Not, r.OlusturmaTarihi);
}
