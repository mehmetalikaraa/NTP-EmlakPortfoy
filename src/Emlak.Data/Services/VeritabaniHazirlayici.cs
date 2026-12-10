using System.Reflection;
using Emlak.Data;
using Emlak.Data.Models;
using Emlak.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Emlak.Data.Services;

public static class VeritabaniHazirlayici
{
    /// <summary>Tablolar yoksa gömülü db/schema.sql'i çalıştırır.</summary>
    public static async Task SemaUygulaAsync(EmlakDbContext db, ILogger log)
    {
        var baglanti = db.Database.GetDbConnection();
        await baglanti.OpenAsync();
        try
        {
            await using (var kontrol = baglanti.CreateCommand())
            {
                kontrol.CommandText = "SELECT to_regclass('public.kullanicilar') IS NOT NULL";
                if ((bool)(await kontrol.ExecuteScalarAsync())!)
                {
                    await KonumKolonlariniEkleAsync(baglanti, log);
                    return;
                }
            }
            using var akis = Assembly.GetExecutingAssembly().GetManifestResourceStream("schema.sql")
                ?? throw new InvalidOperationException("schema.sql gömülü kaynağı bulunamadı.");
            using var okuyucu = new StreamReader(akis);
            await using var komut = baglanti.CreateCommand();
            komut.CommandText = await okuyucu.ReadToEndAsync();
            await komut.ExecuteNonQueryAsync();
            log.LogInformation("Veritabanı şeması uygulandı.");
        }
        finally { await baglanti.CloseAsync(); }
    }

    /// <summary>
    /// Şema güncellemesi: harita özelliğinden önce kurulmuş veritabanlarına ilanlar.enlem/boylam kolonlarını ekler
    /// (boş bırakılabilir, eski kayıtlar bozulmaz) ve mevcut ilanlara il/ilçe/mahalleden yaklaşık başlangıç konumu verir.
    /// Kolonlar zaten varsa hiçbir şey yapmaz.
    /// </summary>
    private static async Task KonumKolonlariniEkleAsync(System.Data.Common.DbConnection baglanti, ILogger log)
    {
        await using (var sorgu = baglanti.CreateCommand())
        {
            sorgu.CommandText = "SELECT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'ilanlar' AND column_name = 'enlem')";
            if ((bool)(await sorgu.ExecuteScalarAsync())!) return;
        }
        await using (var ekle = baglanti.CreateCommand())
        {
            ekle.CommandText = "ALTER TABLE ilanlar ADD COLUMN IF NOT EXISTS enlem double precision CHECK (enlem BETWEEN -90 AND 90), "
                             + "ADD COLUMN IF NOT EXISTS boylam double precision CHECK (boylam BETWEEN -180 AND 180)";
            await ekle.ExecuteNonQueryAsync();
        }

        var ilanlar = new List<(int Id, string Il, string Ilce, string? Mahalle)>();
        await using (var oku = baglanti.CreateCommand())
        {
            oku.CommandText = "SELECT id, il, ilce, mahalle FROM ilanlar WHERE enlem IS NULL";
            await using var r = await oku.ExecuteReaderAsync();
            while (await r.ReadAsync())
                ilanlar.Add((r.GetInt32(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3)));
        }
        foreach (var i in ilanlar)
        {
            if (KonumRehberi.Tahmin(i.Il, i.Ilce, i.Mahalle, i.Id) is not { } k) continue;
            await using var guncelle = baglanti.CreateCommand();
            guncelle.CommandText = $"UPDATE ilanlar SET enlem = {k.Enlem.ToString(System.Globalization.CultureInfo.InvariantCulture)}, "
                                 + $"boylam = {k.Boylam.ToString(System.Globalization.CultureInfo.InvariantCulture)} WHERE id = {i.Id} AND enlem IS NULL";
            await guncelle.ExecuteNonQueryAsync();
        }
        log.LogInformation("İlanlara harita konumu kolonları eklendi; {Sayi} ilana yaklaşık konum verildi.", ilanlar.Count);
    }

    public static async Task TohumlaAsync(EmlakDbContext db, string? adminSifre, bool ornekVeri, ILogger log)
    {
        if (!await db.Kullanicilar.AnyAsync(k => k.KullaniciAdi == "admin"))
        {
            if (string.IsNullOrEmpty(adminSifre))
                log.LogWarning("Seed:AdminSifre tanımlı değil; admin kullanıcısı oluşturulmadı.");
            else
            {
                var admin = new Kullanici { KullaniciAdi = "admin", AdSoyad = "Emlak Danışmanı" };
                admin.SifreHash = new PasswordHasher<Kullanici>().HashPassword(admin, adminSifre);
                db.Kullanicilar.Add(admin);
            }
        }

        if (!await db.MusaitSaatler.AnyAsync())
            for (int gun = 1; gun <= 6; gun++) // Pzt..Cmt
                db.MusaitSaatler.Add(new MusaitSaat { GunHaftasi = gun, Baslangic = new TimeOnly(9, 0), Bitis = new TimeOnly(18, 0) });

        if (ornekVeri && !await db.Ilanlar.AnyAsync())
        {
            var sahipler = new[]
            {
                new EvSahibi { AdSoyad = "Mehmet Yıldız", Telefon = "0532 111 22 33", Email = "mehmet@example.com" },
                new EvSahibi { AdSoyad = "Ayşe Kaya", Telefon = "0533 222 33 44" },
                new EvSahibi { AdSoyad = "Hasan Demir", Telefon = "0535 333 44 55", Not = "Sadece hafta içi aranabilir." },
            };
            db.EvSahipleri.AddRange(sahipler);

            var sira = 0;
            Ilan I(string baslik, IlanTuru tur, IlanTipi tip, decimal fiyat, string il, string ilce, string mah, string? oda, int m2, int yas, int? kat, IlanDurumu durum = IlanDurumu.Aktif, int sahip = 0) =>
                new()
                {
                    Baslik = baslik, Tur = tur, Tip = tip, Fiyat = fiyat, Il = il, Ilce = ilce, Mahalle = mah, OdaSayisi = oda,
                    Oda = IlanKodUretici.OdaToplam(oda), M2 = m2, BinaYasi = yas, Kat = kat, Durum = durum,
                    Aciklama = $"{baslik}. Merkezi konumda, bakımlı ve yatırıma uygun. Detaylar için randevu alabilirsiniz.",
                    EvSahibi = sahipler[sahip % 3], HerkeseAcikKod = IlanKodUretici.Uret(),
                    Enlem = KonumRehberi.Tahmin(il, ilce, mah, ++sira)?.Enlem, Boylam = KonumRehberi.Tahmin(il, ilce, mah, sira)?.Boylam
                };
            db.Ilanlar.AddRange(
                I("Kadıköy'de Deniz Manzaralı 3+1 Daire", IlanTuru.Satilik, IlanTipi.Daire, 6_500_000, "İstanbul", "Kadıköy", "Caddebostan", "3+1", 145, 8, 5),
                I("Beşiktaş'ta Yeni Binada 2+1", IlanTuru.Satilik, IlanTipi.Daire, 8_200_000, "İstanbul", "Beşiktaş", "Levent", "2+1", 105, 2, 9, sahip: 1),
                I("Üsküdar'da Kiralık 1+1 Eşyalı", IlanTuru.Kiralik, IlanTipi.Daire, 28_000, "İstanbul", "Üsküdar", "Acıbadem", "1+1", 60, 12, 3, sahip: 2),
                I("Çankaya'da Geniş 4+1 Daire", IlanTuru.Satilik, IlanTipi.Daire, 5_900_000, "Ankara", "Çankaya", "Çayyolu", "4+1", 190, 5, 4),
                I("Keçiören'de Fırsat 2+1", IlanTuru.Satilik, IlanTipi.Daire, 2_450_000, "Ankara", "Keçiören", "Etlik", "2+1", 95, 15, 2, sahip: 1),
                I("Çankaya'da Kiralık 3+1", IlanTuru.Kiralik, IlanTipi.Daire, 32_000, "Ankara", "Çankaya", "Kızılay", "3+1", 130, 10, 6, sahip: 2),
                I("Bornova'da Bahçeli Villa", IlanTuru.Satilik, IlanTipi.Villa, 14_500_000, "İzmir", "Bornova", "Kazımdirik", "5+2", 320, 4, null),
                I("Karşıyaka'da Denize Yakın 3+1", IlanTuru.Satilik, IlanTipi.Daire, 4_750_000, "İzmir", "Karşıyaka", "Bostanlı", "3+1", 125, 9, 7, sahip: 1),
                I("Konak'ta Kiralık 2+1", IlanTuru.Kiralik, IlanTipi.Daire, 22_500, "İzmir", "Konak", "Alsancak", "2+1", 90, 20, 3, sahip: 2),
                I("Çeşme'de Müstakil Yazlık Villa", IlanTuru.Satilik, IlanTipi.Villa, 18_900_000, "İzmir", "Çeşme", "Alaçatı", "4+1", 250, 3, null),
                I("Seyrek Yatırımlık Arsa", IlanTuru.Satilik, IlanTipi.Arsa, 3_200_000, "İzmir", "Menderes", "Gümüldür", null, 1200, 0, null, sahip: 1),
                I("Kadıköy'de Kiralık Dükkan", IlanTuru.Kiralik, IlanTipi.Isyeri, 85_000, "İstanbul", "Kadıköy", "Moda", null, 70, 25, 0, sahip: 2),
                I("Şişli'de Plaza Ofisi", IlanTuru.Kiralik, IlanTipi.Isyeri, 120_000, "İstanbul", "Şişli", "Mecidiyeköy", null, 180, 6, 11),
                I("Maltepe'de Satılmış 3+1", IlanTuru.Satilik, IlanTipi.Daire, 5_100_000, "İstanbul", "Maltepe", "Cevizli", "3+1", 140, 7, 4, IlanDurumu.Satildi, 1),
                I("Yenimahalle'de Pasif 2+1", IlanTuru.Satilik, IlanTipi.Daire, 2_950_000, "Ankara", "Yenimahalle", "Batıkent", "2+1", 100, 11, 5, IlanDurumu.Pasif, 2));

            db.Musteriler.AddRange(
                new Musteri { AdSoyad = "Ali Veli", Telefon = "0541 100 10 10", ArananTur = IlanTuru.Satilik, MinFiyat = 5_000_000, MaxFiyat = 7_000_000, ArananIl = "İstanbul", ArananIlce = "Kadıköy", MinOda = 3, MaxOda = 4, MinM2 = 120 },
                new Musteri { AdSoyad = "Zeynep Arslan", Telefon = "0542 200 20 20", ArananTur = IlanTuru.Kiralik, MaxFiyat = 30_000, ArananIl = "İstanbul", MinOda = 2, MaxOda = 3 },
                new Musteri { AdSoyad = "Can Öztürk", Telefon = "0543 300 30 30", ArananTur = IlanTuru.Satilik, MaxFiyat = 3_000_000, ArananIl = "Ankara", MinOda = 3, MaxOda = 3, MinM2 = 90 },
                new Musteri { AdSoyad = "Elif Şahin", Telefon = "0544 400 40 40", Email = "elif@example.com", ArananTur = IlanTuru.Satilik, MinFiyat = 10_000_000, ArananIl = "İzmir", ArananIlce = "Çeşme", MinOda = 4 },
                new Musteri { AdSoyad = "Burak Çelik", Telefon = "0545 500 50 50", ArananTur = IlanTuru.Kiralik, ArananIl = "İzmir", MaxFiyat = 25_000, MinOda = 2, MaxOda = 3, MinM2 = 80 });
        }
        await db.SaveChangesAsync();
    }
}
