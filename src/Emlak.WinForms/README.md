# Emlak.WinForms — Windows Forms + DevExpress masaüstü uygulaması

Emlak portföy ve randevu sisteminin ana masaüstü istemcisi (NTP / nesne tabanlı programlama dönem projesi).
Uygulama **API gerektirmez**: `Emlak.Data` projesine başvurur ve `ServisFabrikasi` ile PostgreSQL veritabanına doğrudan bağlanır.

> Bu klasördeki kod Linux ortamında yazıldı; DevExpress paketleri ve Windows Forms orada çalıştırılamadığı için
> **`Emlak.WinForms` projesi henüz derlenip denenmemiştir**. İlk derlemede küçük API/sürüm uyumsuzlukları çıkabilir
> (bkz. "Olası ilk derleme sorunları"). DevExpress'e bağımlı olmayan kısımlar (`Emlak.WinForms.Core` ve testleri) derlenir ve test edilir.

## Katmanlar

| Katman | Proje | İçerik |
|---|---|---|
| Arayüz | `src/Emlak.WinForms` | DevExpress formları, modüller (sayfalar), rapor, AI entegrasyonu |
| İş mantığı / yardımcılar | `src/Emlak.WinForms.Core` | Bağlantı ayarları, biçimlendirme, girdi ayrıştırma, satır/düzenleme modelleri, hata çevirici (DevExpress'siz, test edilebilir) |
| Veri erişimi | `src/Emlak.Data` | Servisler (`IIlanServisi` vb.), repository'ler, `ServisFabrikasi`, EF Core + Npgsql |

OOP öğeleri: `ModulKontrolu` (soyut sınıf) ve `IModul` arayüzü; `KayitListesiModulu<TSatir>` ve `KayitDuzenleFormu<TModel>` (kalıtım + generic);
`IKullaniciMesajlari` (arayüz); `SatirModeli<T>`, `DuzenlemeModeli<TDto>` (generic soyut sınıflar); koleksiyonlar (`List<T>`, `Dictionary`, `HashSet`);
`try/catch` ile `DogrulamaHatasi`, `CakismaHatasi` vb. yakalanması; yapıcı enjeksiyonu ile `UygulamaBaglami` → `ServisKapsami`.

## Kurulum

1. **Visual Studio 2026** (veya 2022 17.8+) — ".NET masaüstü geliştirme" iş yükü, .NET 8 SDK.
2. **DevExpress WinForms** (ticari/deneme lisansı gerekir):
   - *DevExpress Unified Installer* ile kurun; kurulum bir **yerel NuGet kaynağı** ekler
     (genellikle `C:\Program Files\DevExpress 25.2\Components\Offline Packages`), **ya da**
   - DevExpress NuGet feed'ini ekleyin (kişisel feed adresiniz DevExpress hesabınızın *NuGet* sayfasında yazar):
     `dotnet nuget add source <DEVEXPRESS_FEED_ADRESI> -n DevExpress`
     Feed adresi anahtar içerir; repoya veya komut geçmişine paylaşmayın.
3. **Sürüm ayarı**: `src/Emlak.WinForms/Directory.Build.props` içindeki
   `<DevExpressVersion>25.2.*</DevExpressVersion>` değerini kurduğunuz sürüme göre düzenleyin (örn. `24.2.6`).
   Kullanılan paketler: `DevExpress.Win.Design`, `DevExpress.Win.Reporting`, `DevExpress.Win.Charts`.
4. **Veritabanı**: PostgreSQL'de boş bir veritabanı oluşturun (örn. `emlak`):
   ```sql
   CREATE DATABASE emlak;
   ```
   Tablolar, uygulama ilk bağlandığında gömülü `db/schema.sql` ile otomatik kurulur (yetkili bir kullanıcı gerekir).
   Örnek veri (15 ilan, 5 müşteri) için çalıştırmadan önce `EMLAK_ORNEK_VERI=1` tanımlayın.

## Ortam değişkenleri (hiçbiri repoya yazılmaz)

| Değişken | Anlamı |
|---|---|
| `EMLAK_DB` | Npgsql bağlantı dizesi (örn. `Host=localhost;Port=5432;Database=emlak;Username=...;Password=...`). Tanımlıysa kayıtlı ayarlara **göre önceliklidir**. |
| `GEMINI_API_KEY` | Yapay zeka asistanı için anahtar. Yoksa AI düğmeleri Türkçe bilgi verir, uygulama normal çalışır. (`ANTHROPIC_API_KEY` / `EMLAK_AI_SAGLAYICI` için `Emlak.Data.YapayZeka` belgesine bakın.) |
| `EMLAK_YUKLEME` | Fotoğrafların saklandığı klasör (varsayılan: `%LOCALAPPDATA%\Emlak\yuklemeler`). |
| `EMLAK_ORNEK_VERI` | `1`/`true` ise ilk kurulumda örnek veri eklenir. |

`EMLAK_DB` yoksa ya da bağlantı kurulamazsa uygulama **bağlantı penceresini** açar (sunucu, port, veritabanı, kullanıcı, parola, "Bağlantıyı dene").
Ayarlar `%APPDATA%\Emlak\winforms.json` dosyasına yazılır; parola yalnızca "Parolayı hatırla" işaretlenirse saklanır.
Tercihler (emlakçı adı, ilan sayfası adresi, tema): `%APPDATA%\Emlak\winforms-tercihler.json`.

## Çalıştırma

```
Emlak.WinForms.sln dosyasını Visual Studio'da açın  →  başlangıç projesi: Emlak.WinForms  →  F5
```
veya komut satırında (Windows): `dotnet run --project src/Emlak.WinForms`.

`Emlak.WinForms.sln` yalnızca bu uygulamayı ve bağımlılıklarını içerir; Linux'taki `Emlak.sln` bunu **içermez** (DevExpress yoktur).

## Sayfalar

Panel (4 özet kartı, 14 günlük görüntülenme grafiği, en çok ilgi gören ilanlar, bugünkü randevular) · İlanlar (grid, filtre satırı, gruplama,
renkli durum, ekle/düzenle/sil, durum değiştir, fotoğraflar, ilan linkini kopyala, yeni ilanda uyan müşteriler) · Müşteriler (CRUD, eşleşen ilanlar +
uyum yüzdesi, portföy PDF) · Ev Sahipleri · Randevular (durum/tarih filtresi, onayla/reddet/iptal, elle ekle, çakışma uyarısı) ·
Portföy PDF · Yapay Zeka Asistanı (doğal dille arama, düzenlenebilir kriterler; ilan formunda "AI ile açıklama yaz"; portföyde "AI ile müşteri notu") ·
Raporlar (XtraReport ile ilan listesi: önizleme, PDF, Excel; gridden Excel/PDF) · Ayarlar.

`F5` açık sayfayı yeniler.

## Testler

```
dotnet build Emlak.sln
dotnet test tests/Emlak.WinForms.Core.Tests
```
(`Emlak.sln` Linux/Windows'ta derlenir; WinForms projesi bu çözümde değildir.)

## Olası ilk derleme sorunları

- **Tema**: `Program.TemaUygula` içindeki `UserLookAndFeel.Default.SetSkinStyle("WXI")` sürümünüzde `SkinStyle.WXI` isteyebilir; aynı satırı `SetSkinStyle(SkinStyle.WXI)` yapın.
- **Türkçe metinler**: `Altyapi/TurkceYerellestirme.cs` bazı DevExpress metinlerini çevirir; `GridStringId`/`StringId` üyeleri sürümünüzde farklıysa ilgili `case` satırını silin. Tam Türkçe arayüz için DevExpress Localization Service'ten `tr` uydu derlemelerini indirip çıktı klasörüne `tr\` olarak kopyalayabilirsiniz.
- **NuGet**: paketler bulunamazsa DevExpress kaynağının (yerel veya feed) eklendiğini ve `DevExpressVersion` değerinin kaynakta bulunduğunu kontrol edin.
- **Yapay zeka**: `Ai/AiEntegrasyonu.cs` içindeki `YapayZekaFabrikasi.Olustur()` çağrısı (TODO yorumlu) `Emlak.Data.YapayZeka` ile birleşirken ad değişirse tek yerden düzeltilir.
