# Emlak Portföy ve Randevu Sistemi

Emlak danışmanının kendi kullanımı için geliştirilmiş portföy, müşteri ve randevu yönetim uygulaması (Nesne Tabanlı Programlama dönem projesi).

## Özellikler
- İlan yönetimi (ekle, düzenle, sil, fotoğraf, durum: aktif/satıldı/kiralandı)
- Müşteri kriterleri (bölge, bütçe, oda, m²) ve ev sahipleri
- Müşteri kriterine göre ilanları uyum yüzdesiyle sıralama ve seçilenlerden müşteriye özel PDF portföy (QR kodlu)
- Her ilan için herkese açık sayfa: görüntülenme, favori sayısı ve boş saatlerden randevu talebi (çakışma engellenir)
- Panel: bugünkü/bekleyen randevular, en çok ilgi gören ilanlar, görüntülenme grafiği

## Teknolojiler
C# / .NET 8, ASP.NET Core Web API, Entity Framework Core + PostgreSQL, QuestPDF, QRCoder, WPF (mevcut masaüstü istemci), telefona yüklenebilir PWA (`/m/`), xUnit.

## Yapı
- `src/Emlak.Shared` ortak DTO ve enum'lar
- `src/Emlak.Api` API, veritabanı erişimi, herkese açık ilan sayfası, PWA
- `src/Emlak.Desktop.Core`, `src/Emlak.Desktop` masaüstü istemci
- `db/schema.sql` veritabanı şeması, `docs/SPEC.md` teknik şartname, `tests/` testler

## Çalıştırma
1. PostgreSQL'de boş bir veritabanı oluşturun.
2. Ortam değişkenlerini ayarlayın (repoya yazmayın):
   `ConnectionStrings__Default`, `Jwt__Key` (en az 32 karakter), `Seed__AdminSifre`, isteğe bağlı `Seed__OrnekVeri=true`.
3. `dotnet run --project src/Emlak.Api` (tablolar ilk çalıştırmada oluşur).
4. `dotnet test` ile testleri çalıştırın.

Gizli bilgiler (bağlantı dizesi, parola, API anahtarı) repoya yüklenmez; `appsettings.Development.json` `.gitignore`'dadır, örnek için `appsettings.Development.example.json`'a bakın.
