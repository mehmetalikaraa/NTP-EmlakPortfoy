using System.ComponentModel.DataAnnotations;

namespace Emlak.Shared;

public record GirisDto(
    [property: Required(ErrorMessage = "Kullanıcı adı gerekli.")] string KullaniciAdi,
    [property: Required(ErrorMessage = "Şifre gerekli.")] string Sifre);

/// <summary>Giriş sonucu. EmlakciId ile istemci kendi ilanlarını diğer emlakçılarınkinden ayırır.</summary>
public record TokenDto(string Token, DateTime BitisUtc, string AdSoyad, int EmlakciId = 0, string? Telefon = null);

/// <summary>Yeni emlakçı hesabı.</summary>
public record KayitDto
{
    [Required(ErrorMessage = "Kullanıcı adı gerekli."), StringLength(50, MinimumLength = 3, ErrorMessage = "Kullanıcı adı 3-50 karakter olmalı.")]
    [RegularExpression(@"^\s*[A-Za-z0-9._-]+\s*$", ErrorMessage = "Kullanıcı adında yalnızca İngilizce harf, rakam, nokta, tire ve alt çizgi olabilir.")]
    public string KullaniciAdi { get; init; } = "";
    [Required(ErrorMessage = "Şifre gerekli."), StringLength(100, MinimumLength = 6, ErrorMessage = "Şifre en az 6 karakter olmalı.")]
    public string Sifre { get; init; } = "";
    [Required(ErrorMessage = "Ad soyad gerekli."), StringLength(150)] public string AdSoyad { get; init; } = "";
    [Required(ErrorMessage = "Telefon gerekli; diğer emlakçılar ilanlarınız için size bu numaradan ulaşır."), StringLength(30)]
    public string Telefon { get; init; } = "";
}

public record FotografDto(int Id, string Url, int Sira);

public record IlanDto(
    int Id, string Baslik, string? Aciklama, IlanTuru Tur, IlanTipi Tip, decimal Fiyat,
    string Il, string Ilce, string? Mahalle, string? OdaSayisi, int? Oda, int? M2, int? BinaYasi, int? Kat,
    IlanDurumu Durum, int? EvSahibiId, DateTime OlusturmaTarihi, DateTime GuncellemeTarihi,
    string HerkeseAcikKod, int GoruntulenmeSayisi, List<FotografDto> Fotograflar, double? Enlem = null, double? Boylam = null,
    int? EmlakciId = null, string? EmlakciAdi = null, string? EmlakciTelefon = null);

public record IlanKaydetDto
{
    [Required(ErrorMessage = "Başlık gerekli."), StringLength(200)] public string Baslik { get; init; } = "";
    [StringLength(10000)] public string? Aciklama { get; init; }
    public IlanTuru Tur { get; init; }
    public IlanTipi Tip { get; init; }
    [Range(0.01, 1_000_000_000_000, ErrorMessage = "Fiyat 0'dan büyük olmalı.")] public decimal Fiyat { get; init; }
    [Required(ErrorMessage = "İl gerekli."), StringLength(100)] public string Il { get; init; } = "";
    [Required(ErrorMessage = "İlçe gerekli."), StringLength(100)] public string Ilce { get; init; } = "";
    [StringLength(100)] public string? Mahalle { get; init; }
    /// <summary>Örn. "3+1". Toplam oda sayısı (4) sunucuda hesaplanır.</summary>
    [RegularExpression(@"^\d{1,2}(\+\d{1,2})?$", ErrorMessage = "Oda sayısı '3+1' biçiminde olmalı.")] public string? OdaSayisi { get; init; }
    [Range(1, 1_000_000)] public int? M2 { get; init; }
    [Range(0, 500)] public int? BinaYasi { get; init; }
    [Range(-5, 200)] public int? Kat { get; init; }
    public IlanDurumu? Durum { get; init; }
    public int? EvSahibiId { get; init; }
    /// <summary>Düzenlemeye başlanan sürüm (ilanın o anki GuncellemeTarihi). Kayıt o zamandan beri değiştiyse güncelleme reddedilir; boşsa denetlenmez.</summary>
    public DateTime? BilinenGuncelleme { get; init; }
    /// <summary>Haritadan seçilen konum; ikisi birlikte verilir ya da ikisi de boş bırakılır.</summary>
    [Range(-90, 90, ErrorMessage = "Enlem geçersiz.")] public double? Enlem { get; init; }
    [Range(-180, 180, ErrorMessage = "Boylam geçersiz.")] public double? Boylam { get; init; }
}

public record DurumDegistirDto(IlanDurumu Durum);

public record SayfaliSonuc<T>(List<T> Ogeler, int Toplam, int Sayfa, int SayfaBoyutu);

public record EvSahibiDto
{
    public int Id { get; init; }
    [Required(ErrorMessage = "Ad soyad gerekli."), StringLength(150)] public string AdSoyad { get; init; } = "";
    [StringLength(30)] public string? Telefon { get; init; }
    [EmailAddress(ErrorMessage = "E-posta geçersiz."), StringLength(200)] public string? Email { get; init; }
    [StringLength(2000)] public string? Not { get; init; }
}

public record MusteriDto
{
    public int Id { get; init; }
    [Required(ErrorMessage = "Ad soyad gerekli."), StringLength(150)] public string AdSoyad { get; init; } = "";
    [StringLength(30)] public string? Telefon { get; init; }
    [EmailAddress(ErrorMessage = "E-posta geçersiz."), StringLength(200)] public string? Email { get; init; }
    [StringLength(2000)] public string? Not { get; init; }
    public IlanTuru? ArananTur { get; init; }
    public IlanTipi? ArananTip { get; init; }
    public decimal? MinFiyat { get; init; }
    public decimal? MaxFiyat { get; init; }
    [StringLength(100)] public string? ArananIl { get; init; }
    [StringLength(100)] public string? ArananIlce { get; init; }
    public int? MinOda { get; init; }
    public int? MaxOda { get; init; }
    public int? MinM2 { get; init; }
    public int? MaxM2 { get; init; }
    public DateTime OlusturmaTarihi { get; init; }
}

public record EslesenIlanDto(IlanDto Ilan, int Uyum);
public record EslesenMusteriDto(MusteriDto Musteri, int Uyum);

public record PortfoyOlusturDto
{
    public int MusteriId { get; init; }
    [Required, MinLength(1, ErrorMessage = "En az bir ilan seçin."), MaxLength(50)] public List<int> IlanIdleri { get; init; } = new();
}

public record PortfoyGecmisDto(int Id, int? MusteriId, string? MusteriAdi, DateTime OlusturmaTarihi, string PdfAdi, List<int> IlanIdleri);

public record RandevuDto(
    int Id, int IlanId, string? IlanBaslik, int? MusteriId, string TalepEdenAd, string TalepEdenTelefon,
    DateTime Baslangic, DateTime Bitis, RandevuDurumu Durum, string? Not, DateTime OlusturmaTarihi);

public record RandevuEkleDto
{
    public int IlanId { get; init; }
    public int? MusteriId { get; init; }
    [Required(ErrorMessage = "Ad gerekli."), StringLength(150)] public string TalepEdenAd { get; init; } = "";
    [Required(ErrorMessage = "Telefon gerekli."), StringLength(30)] public string TalepEdenTelefon { get; init; } = "";
    public DateTime Baslangic { get; init; }
    /// <summary>Verilmezse başlangıç + 30 dk.</summary>
    public DateTime? Bitis { get; init; }
    [StringLength(2000)] public string? Not { get; init; }
}

/// <summary>Randevu talebinden müşteri kaydı. Yeni: müşteri bu işlemde açıldı.</summary>
public record MusteriyeCevirDto(MusteriDto Musteri, bool Yeni);

public record MusaitSaatDto(int GunHaftasi, TimeOnly Baslangic, TimeOnly Bitis);

public record IlanIlgiDto(int IlanId, string Baslik, int Goruntulenme, int Favori);
public record GunlukGoruntulenmeDto(DateOnly Tarih, int Sayi);
public record PanelDto(
    List<RandevuDto> BugunkuRandevular, int BekleyenRandevuSayisi, int AktifIlanSayisi, int MusteriSayisi,
    List<IlanIlgiDto> IlanBasinaIlgi, List<IlanIlgiDto> EnCokIlgiGoren, List<GunlukGoruntulenmeDto> SonOnDortGun);

// Herkese açık sayfa
public record SlotDto(DateTime Baslangic, string Etiket);
public record RandevuTalepDto
{
    [Required(ErrorMessage = "Ad gerekli."), StringLength(150)] public string Ad { get; init; } = "";
    [Required(ErrorMessage = "Telefon gerekli."), StringLength(30), RegularExpression(@"^(?=(?:\D*\d){10,15}\D*$)[0-9+()\-\s]{10,25}$", ErrorMessage = "Telefon geçersiz (örn. 0532 000 00 00).")] public string Telefon { get; init; } = "";
    public DateTime Baslangic { get; init; }
    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")] public string? Not { get; init; }
    /// <summary>Anti-spam tuzak alanı (bal küpü): insanlar görmez, botlar doldurur.</summary>
    public string? Web { get; init; }
}

// Satış / kiralama kapatma ve kazanç
public record SatisKapatDto
{
    public int IlanId { get; init; }
    public int? MusteriId { get; init; }
    [Required(ErrorMessage = "Alıcı / kiracı adı gerekli."), StringLength(150)] public string AliciAd { get; init; } = "";
    [StringLength(30)] public string? AliciTelefon { get; init; }
    [Range(0.01, 1_000_000_000_000, ErrorMessage = "Son fiyat 0'dan büyük olmalı.")] public decimal SonFiyat { get; init; }
    [Range(0, 1_000_000_000_000, ErrorMessage = "Komisyon negatif olamaz.")] public decimal Komisyon { get; init; }
    public DateOnly Tarih { get; init; }
    [StringLength(2000)] public string? Not { get; init; }
}
public record SatisDto(int Id, int? IlanId, string IlanBaslik, IlanTuru Tur, int? MusteriId, string AliciAd, string? AliciTelefon,
    decimal ListeFiyati, decimal SonFiyat, decimal Komisyon, DateOnly Tarih, string? Not);
/// <summary>Bir ayın toplamı. Ay: ayın ilk günü.</summary>
public record AylikKazancDto(DateOnly Ay, int SatisSayisi, int KiralamaSayisi, decimal Komisyon);
public record KazancOzetiDto(decimal BuAyKomisyon, decimal ToplamKomisyon, int SatisSayisi, int KiralamaSayisi, List<AylikKazancDto> Aylar);

// Müşteri görüşme geçmişi
public record GorusmeKaydetDto
{
    public GorusmeTuru Tur { get; init; }
    /// <summary>Verilmezse şimdi.</summary>
    public DateTime? Tarih { get; init; }
    [StringLength(2000)] public string? Not { get; init; }
    public DateOnly? SonrakiArama { get; init; }
}
public record GorusmeDto(int Id, int MusteriId, string? MusteriAdi, string? MusteriTelefon, GorusmeTuru Tur, DateTime Tarih, string? Not,
    DateOnly? SonrakiArama, bool HatirlatmaTamam);

public record FiyatDegisimiDto(decimal EskiFiyat, decimal YeniFiyat, DateTime Tarih);
