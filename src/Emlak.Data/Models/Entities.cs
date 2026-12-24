using Emlak.Shared;

namespace Emlak.Data.Models;

/// <summary>Tüm varlıkların ortak atası: birincil anahtar (Id) burada tutulur (kalıtım).</summary>
public abstract class BaseEntity
{
    public int Id { get; set; }
}

/// <summary>Bir emlakçının (kullanıcı hesabının) kendisine ait kayıtları. Kayıt sahibi <see cref="EmlakciId"/> ile belirlenir.</summary>
public interface IEmlakciyaAit
{
    /// <summary>Kaydın sahibi olan emlakçı (kullanicilar.id). Eski, sahipsiz kayıtlarda null.</summary>
    int? EmlakciId { get; set; }
}

/// <summary>Emlakçı hesabı. Her emlakçı kendi ilanlarını, müşterilerini ve randevularını yönetir.</summary>
public class Kullanici : BaseEntity
{
    public string KullaniciAdi { get; set; } = "";
    public string SifreHash { get; set; } = "";
    public string AdSoyad { get; set; } = "";
    /// <summary>Diğer emlakçıların ve müşterilerin göreceği iletişim telefonu.</summary>
    public string? Telefon { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
}

public class EvSahibi : BaseEntity, IEmlakciyaAit
{
    public int? EmlakciId { get; set; }
    public string AdSoyad { get; set; } = "";
    public string? Telefon { get; set; }
    public string? Email { get; set; }
    public string? Not { get; set; }
}

/// <summary>İlan herkese görünür (ortak harita); yalnızca sahibi olan emlakçı düzenleyip silebilir.</summary>
public class Ilan : BaseEntity, IEmlakciyaAit
{
    public int? EmlakciId { get; set; }
    public Kullanici? Emlakci { get; set; }
    public string Baslik { get; set; } = "";
    public string? Aciklama { get; set; }
    public IlanTuru Tur { get; set; }
    public IlanTipi Tip { get; set; }
    public decimal Fiyat { get; set; }
    public string Il { get; set; } = "";
    public string Ilce { get; set; } = "";
    public string? Mahalle { get; set; }
    public string? OdaSayisi { get; set; }
    public int? Oda { get; set; }
    public int? M2 { get; set; }
    public int? BinaYasi { get; set; }
    public int? Kat { get; set; }
    public IlanDurumu Durum { get; set; } = IlanDurumu.Aktif;
    public int? EvSahibiId { get; set; }
    public EvSahibi? EvSahibi { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public DateTime GuncellemeTarihi { get; set; } = DateTime.UtcNow;
    public string HerkeseAcikKod { get; set; } = "";
    public int GoruntulenmeSayisi { get; set; }
    /// <summary>Haritadaki konum (WGS84). Konum seçilmemiş eski ilanlarda null.</summary>
    public double? Enlem { get; set; }
    public double? Boylam { get; set; }
    public List<IlanFotografi> Fotograflar { get; set; } = new();
}

public class IlanFotografi : BaseEntity
{
    public int IlanId { get; set; }
    public Ilan? Ilan { get; set; }
    public string DosyaYolu { get; set; } = "";
    public int Sira { get; set; }
}

/// <summary>
/// Fotoğrafın baytları (bulut veritabanında). Ayrı tabloda tutulur ki ilan listeleri fotoğraf içeriğini taşımasın;
/// her bilgisayar ihtiyaç duyduğu fotoğrafı buradan indirip yerel klasörde önbelleğe alır.
/// </summary>
public class IlanFotografVerisi
{
    public int FotoId { get; set; }
    public IlanFotografi? Foto { get; set; }
    public byte[] Veri { get; set; } = Array.Empty<byte>();
}

public class Musteri : BaseEntity, IEmlakciyaAit
{
    public int? EmlakciId { get; set; }
    public string AdSoyad { get; set; } = "";
    public string? Telefon { get; set; }
    public string? Email { get; set; }
    public string? Not { get; set; }
    public IlanTuru? ArananTur { get; set; }
    /// <summary>Aranan emlak tipi (daire, villa...). Null: fark etmez.</summary>
    public IlanTipi? ArananTip { get; set; }
    public decimal? MinFiyat { get; set; }
    public decimal? MaxFiyat { get; set; }
    public string? ArananIl { get; set; }
    public string? ArananIlce { get; set; }
    public int? MinOda { get; set; }
    public int? MaxOda { get; set; }
    public int? MinM2 { get; set; }
    public int? MaxM2 { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
}

public class Favori : BaseEntity
{
    public int IlanId { get; set; }
    public string ZiyaretciKodu { get; set; } = "";
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
}

public class Goruntulenme : BaseEntity
{
    public int IlanId { get; set; }
    public string ZiyaretciKodu { get; set; } = "";
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
}

public class Randevu : BaseEntity, IEmlakciyaAit
{
    public int? EmlakciId { get; set; }
    public int IlanId { get; set; }
    public Ilan? Ilan { get; set; }
    public int? MusteriId { get; set; }
    public string TalepEdenAd { get; set; } = "";
    public string TalepEdenTelefon { get; set; } = "";
    public DateTime Baslangic { get; set; }
    public DateTime Bitis { get; set; }
    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;
    public string? Not { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
}

public class Portfoy : BaseEntity, IEmlakciyaAit
{
    public int? EmlakciId { get; set; }
    public int? MusteriId { get; set; }
    public Musteri? Musteri { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
    public string PdfAdi { get; set; } = "";
    public List<PortfoyIlani> Ilanlar { get; set; } = new();
}

public class PortfoyIlani
{
    public int PortfoyId { get; set; }
    public int IlanId { get; set; }
}

public class MusaitSaat : BaseEntity, IEmlakciyaAit
{
    public int? EmlakciId { get; set; }
    public int GunHaftasi { get; set; }
    public TimeOnly Baslangic { get; set; }
    public TimeOnly Bitis { get; set; }
}

/// <summary>Kapatılmış satış ya da kiralama. İlan silinse de kazanç kaydı korunur (başlık ve alıcı adı kopyalanır).</summary>
public class Satis : BaseEntity, IEmlakciyaAit
{
    public int? EmlakciId { get; set; }
    public int? IlanId { get; set; }
    public Ilan? Ilan { get; set; }
    public string IlanBaslik { get; set; } = "";
    public IlanTuru Tur { get; set; }
    public int? MusteriId { get; set; }
    public string AliciAd { get; set; } = "";
    public string? AliciTelefon { get; set; }
    /// <summary>Kapanış anında ilanda yazan fiyat; pazarlık payını görmek için saklanır.</summary>
    public decimal ListeFiyati { get; set; }
    public decimal SonFiyat { get; set; }
    public decimal Komisyon { get; set; }
    public DateOnly Tarih { get; set; }
    public string? Not { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
}

/// <summary>Müşteriyle yapılan bir görüşme ve (varsa) sonraki arama günü.</summary>
public class Gorusme : BaseEntity, IEmlakciyaAit
{
    public int? EmlakciId { get; set; }
    public int MusteriId { get; set; }
    public Musteri? Musteri { get; set; }
    public GorusmeTuru Tur { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
    public string? Not { get; set; }
    public DateOnly? SonrakiArama { get; set; }
    /// <summary>Hatırlatılan arama yapıldı ya da artık gerekmiyor.</summary>
    public bool HatirlatmaTamam { get; set; }
    public DateTime OlusturmaTarihi { get; set; } = DateTime.UtcNow;
}

/// <summary>İlanın bir fiyat değişikliği.</summary>
public class FiyatDegisimi : BaseEntity
{
    public int IlanId { get; set; }
    public decimal EskiFiyat { get; set; }
    public decimal YeniFiyat { get; set; }
    public DateTime Tarih { get; set; } = DateTime.UtcNow;
}
