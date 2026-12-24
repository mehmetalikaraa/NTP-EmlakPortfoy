using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Shared;

namespace Emlak.Data.Services;

public record EslesenIlan(Ilan Ilan, int Uyum);
public record EslesenMusteri(Musteri Musteri, int Uyum);
/// <param name="Yeni">Müşteri bu işlemde mi açıldı (false: kayıtlı müşteri bulundu).</param>
public record MusteriyeCevirmeSonucu(Musteri Musteri, bool Yeni);
/// <param name="Acik">Henüz bitmemiş bekleyen/onaylı randevular.</param>
/// <param name="Toplam">Geçmiş ve kapanmışlar dahil bütün randevular.</param>
public record IlanRandevuOzeti(int Acik, int Toplam);
public record PortfoyUretimSonucu(Portfoy Kayit, byte[] Pdf);

/// <summary>İlan iş mantığı. Hatalar Emlak.Data.Hatalar altındaki özel istisnalarla bildirilir.</summary>
public interface IIlanServisi
{
    Task<SayfaliSonuc<Ilan>> ListeleAsync(IlanFiltre filtre, int sayfa = 1, int sayfaBoyutu = 20, CancellationToken ct = default);
    Task<Ilan> GetirAsync(int id, CancellationToken ct = default);
    Task<Ilan> OlusturAsync(IlanKaydetDto dto, CancellationToken ct = default);
    Task<Ilan> GuncelleAsync(int id, IlanKaydetDto dto, CancellationToken ct = default);
    Task<Ilan> DurumDegistirAsync(int id, IlanDurumu durum, CancellationToken ct = default);
    /// <summary>
    /// İlanı siler; diskten silinmesi gereken fotoğraf yollarını döndürür. İlana ait randevu kaydı varsa ve
    /// <paramref name="randevularlaBirlikte"/> false ise silmez, <see cref="Hatalar.GecersizIslemHatasi"/> fırlatır.
    /// </summary>
    Task<IReadOnlyList<string>> SilAsync(int id, bool randevularlaBirlikte = false, CancellationToken ct = default);
    /// <summary>İlana ait randevu sayıları (satış ve silme öncesi uyarı için).</summary>
    Task<IlanRandevuOzeti> RandevuOzetiAsync(int id, CancellationToken ct = default);
}

public interface IMusteriServisi
{
    Task<List<Musteri>> ListeleAsync(string? arama = null, CancellationToken ct = default);
    Task<Musteri> GetirAsync(int id, CancellationToken ct = default);
    Task<Musteri> OlusturAsync(MusteriDto dto, CancellationToken ct = default);
    Task<Musteri> GuncelleAsync(int id, MusteriDto dto, CancellationToken ct = default);
    Task SilAsync(int id, CancellationToken ct = default);
}

public interface IEvSahibiServisi
{
    Task<List<EvSahibi>> ListeleAsync(CancellationToken ct = default);
    Task<EvSahibi> GetirAsync(int id, CancellationToken ct = default);
    Task<EvSahibi> OlusturAsync(EvSahibiDto dto, CancellationToken ct = default);
    Task<EvSahibi> GuncelleAsync(int id, EvSahibiDto dto, CancellationToken ct = default);
    Task SilAsync(int id, CancellationToken ct = default);
}

public interface IRandevuServisi
{
    Task<List<Randevu>> ListeleAsync(RandevuDurumu? durum = null, DateOnly? tarih = null, CancellationToken ct = default);
    /// <summary>Herkese açık sayfadan gelen talep: geçerli slot olmalı, durum Bekliyor olur.</summary>
    Task<Randevu> TalepOlusturAsync(string ilanKodu, string ad, string telefon, DateTime baslangic, CancellationToken ct = default);
    /// <summary>Emlakçının elle eklediği randevu: doğrudan Onaylandi olur. Çakışma -> CakismaHatasi.</summary>
    Task<Randevu> ElleEkleAsync(RandevuEkleDto dto, CancellationToken ct = default);
    Task<Randevu> OnaylaAsync(int id, CancellationToken ct = default);
    Task<Randevu> ReddetAsync(int id, CancellationToken ct = default);
    Task<Randevu> IptalAsync(int id, CancellationToken ct = default);
    /// <summary>
    /// Talep sahibini müşteri yapar: aynı telefonlu müşteri varsa onu kullanır, yoksa talepten (ad, telefon, ilanın türü ve bölgesi) yeni müşteri açar.
    /// Bu kişinin henüz bağlanmamış diğer randevuları da aynı müşteriye bağlanır. Tekrar çağrılırsa bağlı müşteriyi döndürür.
    /// </summary>
    Task<MusteriyeCevirmeSonucu> MusteriyeCevirAsync(int randevuId, CancellationToken ct = default);
    Task<List<DateTime>> BosSlotlarAsync(DateOnly tarih, CancellationToken ct = default);
    Task<List<DateTime>> EmlakciBosSlotlariAsync(int? emlakciId, DateOnly tarih, CancellationToken ct = default);
    Task<List<MusaitSaat>> MusaitSaatleriGetirAsync(CancellationToken ct = default);
    Task MusaitSaatleriKaydetAsync(IEnumerable<MusaitSaatDto> saatler, CancellationToken ct = default);
}

public interface IPanelServisi
{
    Task<PanelDto> GetirAsync(CancellationToken ct = default);
}

public interface IPortfoyServisi
{
    Task<List<EslesenIlan>> EslesenIlanlarAsync(int musteriId, int? minUyum = null, CancellationToken ct = default);
    Task<List<EslesenMusteri>> EslesenMusterilerAsync(int ilanId, int? minUyum = null, CancellationToken ct = default);
    Task<PortfoyUretimSonucu> PdfOlusturAsync(PortfoyOlusturDto dto, string emlakciAdi, string genelUrl, CancellationToken ct = default);
    Task<List<Portfoy>> GecmisAsync(CancellationToken ct = default);
}

/// <summary>Satış ve kiralama kapatma; aylık kazanç (komisyon) özeti.</summary>
public interface ISatisServisi
{
    /// <summary>İlanı kapatır: satış kaydını ekler ve ilanı Satıldı/Kiralandı yapar (tek işlem).</summary>
    Task<Satis> KapatAsync(SatisKapatDto dto, CancellationToken ct = default);
    /// <summary>Yanlış girilen satışı siler ve ilanı yeniden Aktif yapar.</summary>
    Task GeriAlAsync(int id, CancellationToken ct = default);
    Task<List<Satis>> ListeleAsync(DateOnly? baslangic = null, DateOnly? bitis = null, CancellationToken ct = default);
    /// <summary>Son <paramref name="aySayisi"/> ay (boş aylar 0 olarak dahil), eskiden yeniye.</summary>
    Task<KazancOzetiDto> KazancAsync(int aySayisi = 12, CancellationToken ct = default);
}

/// <summary>Müşteri görüşme geçmişi ve sonraki arama hatırlatmaları.</summary>
public interface IGorusmeServisi
{
    Task<List<Gorusme>> ListeleAsync(int musteriId, CancellationToken ct = default);
    /// <summary>Görüşmeyi ekler; aynı müşterinin açık hatırlatmaları tamamlanmış sayılır.</summary>
    Task<Gorusme> EkleAsync(int musteriId, GorusmeKaydetDto dto, CancellationToken ct = default);
    Task SilAsync(int id, CancellationToken ct = default);
    /// <summary>Günü gelmiş ya da geçmiş, tamamlanmamış aramalar (müşteri dahil), en eskiden başlayarak.</summary>
    Task<List<Gorusme>> BekleyenAramalarAsync(CancellationToken ct = default);
    Task HatirlatmaTamamlaAsync(int id, CancellationToken ct = default);
}
