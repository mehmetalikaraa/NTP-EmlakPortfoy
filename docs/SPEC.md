# Emlak Portföy ve Randevu Sistemi — Teknik Spec

Tek kişilik NTP (C#) dönem sonu projesi. Şartlar: C#, veritabanına bağlı, exe olarak çalışır, **DevExpress yok**.
Uygulama yalnızca emlakçı içindir. Müşteri tarafında uygulama yok; sadece her ilanın herkese açık web sayfası var.

## Çözüm yapısı (.NET 8)
```
src/Emlak.Api/        ASP.NET Core Web API + Razor sayfaları (herkese açık ilan sayfası), EF Core + Npgsql
src/Emlak.Shared/     DTO'lar, enum'lar (API ve MAUI paylaşır)
src/Emlak.App/        .NET MAUI (Windows exe + Android)  -- ayrı aşama
db/schema.sql         PostgreSQL şeması (EF migration ile aynı sonuç, elle de çalıştırılabilir)
tests/Emlak.Api.Tests integration testleri (xUnit)
```
Bağlantı dizesi ortam değişkeni / appsettings `ConnectionStrings:Default`. Secret'lar repoya girmez.

## Veritabanı (PostgreSQL)
- `kullanicilar` (id, kullanici_adi unique, sifre_hash, ad_soyad) — emlakçı girişi, JWT.
- `ev_sahipleri` (id, ad_soyad, telefon, email, not)
- `ilanlar` (id, baslik, aciklama, tur [satilik|kiralik], tip [daire|villa|arsa|isyeri], fiyat numeric, il, ilce, mahalle, oda_sayisi (örn "3+1" -> oda int toplam ayrı: oda int), m2 int, bina_yasi int, kat int, durum [aktif|satildi|kiralandi|pasif], ev_sahibi_id fk null, olusturma_tarihi, guncelleme_tarihi, herkese_acik_kod unique (kısa rastgele slug), goruntulenme_sayisi int default 0)
- `ilan_fotograflari` (id, ilan_id fk cascade, dosya_yolu, sira)
- `musteriler` (id, ad_soyad, telefon, email, not, aranan_tur, aranan_tip, min_fiyat, max_fiyat, aranan_il, aranan_ilce, min_oda, max_oda, min_m2, max_m2, olusturma_tarihi)
- `favoriler` (id, ilan_id fk, ziyaretci_kodu text, tarih) — unique(ilan_id, ziyaretci_kodu); ziyaretçi kodu tarayıcı çerezinden
- `goruntulenmeler` (id, ilan_id fk, ziyaretci_kodu, tarih)
- `randevular` (id, ilan_id fk, musteri_id fk null, talep_eden_ad, talep_eden_telefon, baslangic timestamptz, bitis timestamptz, durum [bekliyor|onaylandi|reddedildi|iptal], not, olusturma_tarihi)
  - Çakışma kuralı: aynı emlakçı için onaylı/bekleyen randevular çakışamaz (exclusion constraint `tstzrange` + btree_gist, durum in (bekliyor, onaylandi) için).
- `portfoyler` (id, musteri_id fk, olusturma_tarihi, pdf_adi) + `portfoy_ilanlari` (portfoy_id, ilan_id) — oluşturulan PDF geçmişi.
- `musait_saatler` (id, gun_haftasi 0-6, baslangic time, bitis time) — emlakçının haftalık çalışma saatleri; randevu slotları bundan türer (30 dk slot).

İndeksler: ilanlar(durum, tur, il, ilce, fiyat), randevular(baslangic), favoriler(ilan_id).
Seed: 1 emlakçı (kullanıcı `admin`, şifre ortam değişkeni veya dev için `admin123` sadece Development), örnek 15 ilan, 5 müşteri, çalışma saatleri Pzt–Cmt 09:00–18:00.

## API (JWT, emlakçı) — `/api/...`
- `POST /api/auth/login` -> {token}
- CRUD: `/api/ilanlar` (liste filtre+sayfalama, GET id, POST, PUT, DELETE), `/api/ilanlar/{id}/fotograf` (POST multipart, DELETE), durum değiştirme `PATCH /api/ilanlar/{id}/durum` (satıldı/kiralandı olunca açık randevular iptal edilir). Randevu kaydı olan ilan yalnızca `DELETE ...?onay=true` ile silinir, yoksa 409. PUT, `bilinenGuncelleme` eskiyse 409 döner
- CRUD: `/api/musteriler`, `/api/ev-sahipleri`
- `GET /api/musteriler/{id}/eslesen-ilanlar` -> uyum yüzdesi (0-100) ile sıralı ilanlar. Puan: tür ve (seçildiyse) emlak tipi zorunlu, bütçeyi %25'ten fazla aşan ilan önerilmez, fiyat aralığı %35, il/ilçe %25, oda %20, m2 %20; kısmi uyum (bütçe %10 aşımı gibi) kısmi puan; durum=aktif olanlar. Puanlama saf bir sınıfta (`EslestirmeServisi`) birim testli.
- `GET /api/ilanlar/{id}/eslesen-musteriler` -> yeni ilan eklenince uyan müşteriler (aynı servis tersine).
- `POST /api/portfoyler` {musteriId, ilanIdleri[]} -> QuestPDF ile PDF üretir (kapak: müşteri adı, tarih, emlakçı; her ilan 1 sayfa: fotoğraf, başlık, fiyat, özellikler, açıklama, ilan linki + QR kodu (QRCoder)), `application/pdf` döner, geçmişe kaydeder. `GET /api/portfoyler` geçmiş.
- `GET /api/randevular?durum=&tarih=` , `PATCH /api/randevular/{id}/onayla|reddedir`, emlakçı elle de ekleyebilir `POST`.
- `GET /api/panel` -> bugünkü randevular, bekleyen randevu sayısı, aktif ilan sayısı, müşteri sayısı, ilan başına görüntülenme/favori, en çok ilgi gören 5 ilan, son 14 gün görüntülenme grafiği verisi.
- `GET/PUT /api/musait-saatler`

## Herkese açık (auth yok) — Razor / minimal
- `GET /i/{kod}` ilan sayfası (mobil uyumlu, Türkçe): fotoğraflar, özellikler, "Favoriye ekle" (AJAX), boş saatlerden randevu talebi formu. Her gösterimde `goruntulenmeler` kaydı (aynı ziyaretçi aynı ilana 30 dk içinde tekrar sayılmaz), `goruntulenme_sayisi` artar. Ziyaretçi kodu çerezle.
- `GET /i/{kod}/slotlar?tarih=` boş 30 dk slotlar (çalışma saatleri − bekleyen/onaylı randevular − geçmiş).
- `POST /i/{kod}/favori` toggle, `POST /i/{kod}/randevu` talep (ad, telefon, slot). Çakışma -> 409 ve anlamlı mesaj. Basit rate limit.
- Sahibinden'den veri çekme YOK.

## Kalite kuralları
- Tüm kullanıcıya dönük metinler Türkçe. Kod identifier'ları Türkçe veya İngilizce tutarlı olabilir (Türkçe tercih).
- Her aşama `dotnet build` ve `dotnet test` temiz olmalı. Gerçek PostgreSQL ile (yerel `postgresql` servisi, test DB) doğrulanır.
- Şifre hash: ASP.NET Identity PasswordHasher veya BCrypt. SQL injection'a karşı sadece EF/parametre.
- Commit mesajları Türkçe; Claude/yapay zekâ satırı EKLENMEZ.
