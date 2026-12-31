# Emlak Portföy ve Randevu Sistemi

[![Testler](https://github.com/mehmetalikaraa/ntp-emlakportfoy/actions/workflows/testler.yml/badge.svg)](https://github.com/mehmetalikaraa/ntp-emlakportfoy/actions/workflows/testler.yml)

Emlak danışmanının ilanlarını, müşterilerini, ev sahiplerini ve randevularını yönettiği masaüstü uygulaması ve müşterilerin aktif ilanları inceleyip randevu talep ettiği web arayüzü.
Nesne Tabanlı Programlama dönem projesidir.

- **Masaüstü (danışman):** C# Windows Forms + DevExpress, PostgreSQL, Entity Framework Core
- **Web (müşteri):** ASP.NET Core Razor Pages; yalnızca aktif ilanlar. Ana sayfada filtreli liste (tür, tip, il/ilçe, oda, fiyat, m², sıralama), `/i/{kod}` ilan detayı (galeri, favori, **Randevu al**), `/favorilerim`. Gelen talepler masaüstündeki *Randevular* sayfasında "Bekliyor" olarak görünür.
- **Yapay zeka:** Google Gemini ile doğal dilde ilan arama, ilan açıklaması ve portföy notu üretimi
- Yazılı rapor: [`docs/Rapor.docx`](docs/Rapor.docx)

## Özellikler

- **Çok emlakçılı:** her emlakçı kendi hesabıyla girer (masaüstünde giriş / yeni hesap penceresi, API'de `/api/auth/login` ve `/api/auth/kayit`).
  İlanlar herkese görünür: **Harita**'da sizin ilanlarınız yeşil-mavi, diğer emlakçılarınkiler turuncu iğnedir; başka emlakçının ilanında adı ve telefonu görünür.
  **İlanlarım** yalnızca kendi ilanlarınızı listeler; yalnızca ilanın sahibi düzenler, siler, fotoğraf ekler. Müşteriler, ev sahipleri, randevular,
  portföyler ve çalışma saatleri emlakçıya özeldir. Müşterinin sitede aldığı randevu, ilanın sahibine düşer. Yetki denetimi tek noktadadır:
  `EmlakDbContext` (sorgu filtreleri + kaydederken sahiplik denetimi, ihlalde `YetkiHatasi`).
  Tek emlakçılı sürümden kalan kayıtlar, açılan **ilk hesaba** otomatik aktarılır.
- İlan yönetimi: ekle, düzenle, sil, fotoğraf, durum (aktif / satıldı / kiralandı / pasif)
- Müşteri kriterleri (tür, emlak tipi, bölge, bütçe, oda, m²) ve ev sahibi kayıtları
- Müşteri kriterine göre ilanları **uyum yüzdesiyle** sıralama; yeni ilana uyan müşterileri gösterme
- Seçilen ilanlardan müşteriye özel, QR kodlu **PDF portföy** (QuestPDF) ve geçmişi
- Randevu yönetimi: onayla / reddet / iptal, elle ekleme, çakışma engelleme (veritabanı kısıtı dahil), haftalık çalışma saatleri
- Panel: bugünkü/bekleyen randevular, en çok ilgi gören ilanlar, 14 günlük görüntülenme grafiği
- Raporlar: DevExpress XtraReport ile ilan listesi (önizleme, PDF, Excel); gridlerden Excel/PDF dışa aktarma
- **Yapay zeka asistanı:** müşteri-ilan eşleştirme (neden uygun / eksik gerekçesiyle), ilan fiyat ve performans analizi (benzer ilanlara göre sapma %, çok bakılıp randevu alınmayan ilan uyarısı), doğal dille arama ("Kadıköy'de 5 milyon altı 3+1 satılık daire"), ilan açıklaması yazma, portföy için müşteri notu
- **Satış ve kiralama kapatma:** alıcı, son fiyat ve komisyon kaydı; aylık kazanç grafiği ve raporu
- **Randevu takvimi:** gün, hafta ve ay görünümü (DevExpress SchedulerControl)
- **Yapay zeka sohbeti:** "Bugün kimi aramalıyım?" gibi soruları uygulamadaki gerçek verilerle yanıtlar
- **Görüşme geçmişi:** müşteriyle yapılan arama, ziyaret ve notlar; sonraki arama günü zilde hatırlatılır
- **WhatsApp:** hazır mesajla ilan gönderme ve randevu onayı
- **Fiyat geçmişi:** her fiyat değişikliği kaydedilir; son 30 günde düşen fiyat sitede "Fiyat düştü" etiketiyle görünür
- **Talebi müşteriye çevirme:** siteden gelen randevu talebindeki kişi tek tıkla müşteri kaydı olur
- **Otomatik testler:** her değişiklikte GitHub Actions testleri gerçek PostgreSQL ile çalıştırır, masaüstünü derler

## Teknolojiler

C# / .NET 8 · Windows Forms · DevExpress WinForms 25.2 · PostgreSQL · EF Core 8 + Npgsql · ASP.NET Core · QuestPDF · QRCoder · Google Gemini API · xUnit

## Mimari

```
src/Emlak.WinForms        Arayüz: DevExpress formları, modüller (sayfalar), XtraReport, yapay zeka ekranı
src/Emlak.WinForms.Core   Arayüz yardımcıları: bağlantı ayarları, biçimlendirme, grid modelleri (DevExpress'siz, test edilebilir)
src/Emlak.Data            İş mantığı + veri erişimi: servisler, repository'ler, EF Core, özel istisnalar, yapay zeka
src/Emlak.Shared          Ortak DTO ve enum'lar
src/Emlak.Api             ASP.NET Core API ve müşteri web arayüzü
db/schema.sql             PostgreSQL şeması (uygulama ilk bağlantıda otomatik kurar)
tests/                    xUnit testleri
```

OOP: `BaseEntity` kalıtımı, generic `Repository<T>` ve `IRepository<T>`, servis arayüzleri, `EmlakHatasi` özel istisna hiyerarşisi, soyut/generic `ModulKontrolu`, `KayitListesiModulu<T>`, `KayitDuzenleFormu<T>`, `SatirModeli<T>`, `IMetinUretici` ile değiştirilebilir yapay zeka sağlayıcıları. Ayrıntı ve dosya referansları için raporun 3.4 bölümüne bakın.

## Veritabanı (ER)

```mermaid
erDiagram
    ev_sahipleri ||--o{ ilanlar : sahibi
    ilanlar ||--o{ ilan_fotograflari : icerir
    ilanlar ||--o{ favoriler : ""
    ilanlar ||--o{ goruntulenmeler : ""
    ilanlar ||--o{ randevular : ""
    musteriler ||--o{ randevular : ""
    musteriler ||--o{ portfoyler : ""
    portfoyler ||--o{ portfoy_ilanlari : ""
    ilanlar ||--o{ portfoy_ilanlari : ""
    ilanlar ||--o{ fiyat_gecmisi : ""
    ilanlar |o--o{ satislar : ""
    musteriler |o--o{ satislar : ""
    musteriler ||--o{ gorusmeler : ""
    kullanicilar
    musait_saatler
```

Aynı saate iki randevu verilemez: `randevular` tablosunda `EXCLUDE USING gist (tstzrange(baslangic, bitis) WITH &&)` kısıtı vardır. Diyagramlar için [`docs/img`](docs/img).

## Kurulum ve çalıştırma

### Gereksinimler
- Windows, **Visual Studio 2026** (veya 2022 17.8+), ".NET masaüstü geliştirme" iş yükü, .NET 8 SDK
- **DevExpress WinForms 25.2** (ticari/30 günlük deneme). [Unified Installer](https://www.devexpress.com/products/try/) yerel NuGet kaynağını ekler; ya da kendi DevExpress NuGet feed adresinizi ekleyin:
  `dotnet nuget add source <DEVEXPRESS_FEED_ADRESI> -n DevExpress` (feed adresi anahtar içerir, paylaşmayın)
- Docker (PostgreSQL için) veya yerel PostgreSQL 13+
- Sürüm `src/Emlak.WinForms/Directory.Build.props` içindeki `DevExpressVersion` ile ayarlanır.

### 1. PostgreSQL'i Docker ile başlatın
```bash
docker run --name emlak-pg -d -p 5432:5432 \
  -e POSTGRES_USER=emlak -e POSTGRES_PASSWORD=<guclu-bir-parola> -e POSTGRES_DB=emlak \
  -v emlak-pgdata:/var/lib/postgresql/data postgres:16
```
Tablolar uygulama ilk bağlandığında `db/schema.sql` ile otomatik oluşturulur (`btree_gist` uzantısı için veritabanı sahibi kullanıcı yeterlidir).

### 2. Ortam değişkenleri (hiçbiri repoya yazılmaz)

| Değişken | Anlamı |
|---|---|
| `EMLAK_DB` | Npgsql bağlantı dizesi, örn. `Host=localhost;Port=5432;Database=emlak;Username=emlak;Password=<parola>`. Tanımlı değilse uygulama açılışta **bağlantı penceresi** gösterir. |
| `GEMINI_API_KEY` | Yapay zeka özellikleri için [Google AI Studio](https://aistudio.google.com/apikey) anahtarı. Yoksa AI düğmeleri bilgi mesajı verir, uygulama normal çalışır. |
| `EMLAK_AI_SAGLAYICI` / `ANTHROPIC_API_KEY` / `EMLAK_AI_MODEL` | İsteğe bağlı: sağlayıcıyı `claude`'a çevirme ve model seçimi. |
| `EMLAK_YUKLEME` | Fotoğrafların klasörü; API ve masaüstü uygulamaları ortak kullanır (varsayılan `%LOCALAPPDATA%\Emlak\yuklemeler`). |
| `EMLAK_ORNEK_VERI` | `1` ise ilk kurulumda örnek ilan ve müşteriler eklenir. |

PowerShell örneği:
```powershell
$env:EMLAK_DB = "Host=localhost;Port=5432;Database=emlak;Username=emlak;Password=<parola>"
$env:GEMINI_API_KEY = "<anahtar>"
$env:EMLAK_ORNEK_VERI = "1"
```

### 3. Masaüstü uygulamasını çalıştırın
`Emlak.WinForms.sln` dosyasını Visual Studio'da açın, başlangıç projesi `Emlak.WinForms`, **F5**. Komut satırı: `dotnet run --project src/Emlak.WinForms`.
Uygulama API gerektirmez; `Emlak.Data` üzerinden veritabanına doğrudan bağlanır. Ayrıntılar: [`src/Emlak.WinForms/README.md`](src/Emlak.WinForms/README.md).

### 4. Müşteri web sitesi / API (isteğe bağlı)
```bash
export ConnectionStrings__Default="Host=localhost;Port=5432;Database=emlak;Username=emlak;Password=<parola>"
export Jwt__Key="<en az 32 karakterlik rastgele metin>"
export Seed__AdminSifre="<emlakci-giris-parolasi>"
dotnet run --project src/Emlak.Api
```
Tarayıcıda `http://localhost:5235/` (`dotnet run` varsayılanı; `launchSettings.json`). Müşteri tarafından alınan randevular aynı veritabanına yazıldığı için masaüstü uygulamasında hemen görünür.

### 5. Bulut kurulumu (birden çok emlakçı, hiçbir şey kurmadan)

Masaüstü uygulaması doğrudan buluttaki PostgreSQL'e bağlanır; müşteri sitesi ve telefon paneli (API) Docker ile yayınlanır.
Fotoğraflar da veritabanında tutulur (`ilan_fotograf_verileri`), böylece her bilgisayar ve site aynı fotoğrafları görür.

1. **Veritabanı (Neon, ücretsiz):** [neon.com](https://neon.com) → proje oluşturun → *Connect* → bağlantı adresini kopyalayın
   (`postgresql://...neon.tech/neondb?sslmode=require`). Bu adres Npgsql biçimine kendiliğinden çevrilir.
2. **Site + API (Render, ücretsiz):** [render.com](https://render.com) → *New → Blueprint* → bu repoyu seçin (`render.yaml`).
   `ConnectionStrings__Default` için Neon adresini, `Uygulama__GenelUrl` için Render'ın verdiği adresi girin. `Jwt__Key` otomatik üretilir.
   Ücretsiz planda servis boştayken uyur; ilk istek yarım dakika kadar sürebilir.
3. **Masaüstü exe:** `src/Emlak.WinForms/bulut.example.json` dosyasını `bulut.json` adıyla kopyalayıp Neon adresini ve site adresini yazın,
   sonra Windows'ta `.\yayinla.ps1`.
   `yayin\EmlakPortfoy.exe` .NET ve DevExpress'i içinde taşır. [Inno Setup](https://jrsoftware.org/isinfo.php) kuruluysa
   (`winget install -e --id JRSoftware.InnoSetup`) kurulum dosyası `yayin\EmlakPortfoyKurulum.exe` de üretilir: emlakçı bunu çalıştırır,
   masaüstü ve Başlat menüsü kısayolları oluşur, Windows ayarlarından kaldırılabilir. Açılışta herkes kendi hesabını oluşturur.
   `bulut.json` parola içerir, repoya eklenmez (`.gitignore`).

> Not: veritabanı parolası exe'nin içindedir; yetki denetimi uygulamada yapılır. Dönem projesi için yeterli, gerçek kullanımda masaüstünün de API üzerinden çalışması gerekir.

### Testler
```bash
dotnet test Emlak.sln
```
`Emlak.sln` DevExpress gerektirmeyen projeleri içerir (Linux/Windows). `Emlak.WinForms` yalnızca `Emlak.WinForms.sln` içindedir; DevExpress kurulu Windows makinede derlenir. Veritabanı testleri çalışan bir PostgreSQL gerektirir.

## Güvenlik

API anahtarı, bağlantı dizesi ve parolalar repoya yüklenmez; ortam değişkenlerinden okunur. `appsettings.Development.json` `.gitignore`'dadır, örnek için `appsettings.Development.example.json`'a bakın.
