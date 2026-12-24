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
                    await CokluEmlakciKolonlariniEkleAsync(baglanti, log);
                    await ArananTipKolonunuEkleAsync(baglanti, log);
                    await SatisGorusmeFiyatTablolariniEkleAsync(baglanti, log);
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

    /// <summary>Sahibi olan tablolar (emlakci_id kolonu taşıyanlar).</summary>
    internal static readonly string[] SahipliTablolar = { "ilanlar", "ev_sahipleri", "musteriler", "randevular", "portfoyler", "musait_saatler" };

    /// <summary>
    /// Şema güncellemesi: tek emlakçılı sürümle kurulmuş veritabanlarına emlakçı sahipliği kolonlarını ekler ve randevu
    /// çakışma kısıtını emlakçı bazlı yapar. Mevcut kayıtlar sahipsiz (null) kalır; ilk emlakçı hesabı açılınca ona aktarılır.
    /// </summary>
    private static async Task CokluEmlakciKolonlariniEkleAsync(System.Data.Common.DbConnection baglanti, ILogger log)
    {
        await using (var sorgu = baglanti.CreateCommand())
        {
            sorgu.CommandText = "SELECT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'ilanlar' AND column_name = 'emlakci_id')";
            if ((bool)(await sorgu.ExecuteScalarAsync())!) return;
        }
        var sql = new System.Text.StringBuilder("""
            ALTER TABLE kullanicilar ADD COLUMN IF NOT EXISTS telefon varchar(30),
                                     ADD COLUMN IF NOT EXISTS olusturma_tarihi timestamptz NOT NULL DEFAULT now();
            """);
        foreach (var t in SahipliTablolar)
        {
            var silinince = t == "musait_saatler" ? "CASCADE" : "SET NULL";
            sql.AppendLine($"ALTER TABLE {t} ADD COLUMN IF NOT EXISTS emlakci_id integer REFERENCES kullanicilar(id) ON DELETE {silinince};");
        }
        sql.Append("""
            CREATE TABLE IF NOT EXISTS ilan_fotograf_verileri (
                foto_id integer PRIMARY KEY REFERENCES ilan_fotograflari(id) ON DELETE CASCADE,
                veri    bytea NOT NULL);
            CREATE INDEX IF NOT EXISTS ix_ilanlar_emlakci ON ilanlar (emlakci_id);
            CREATE INDEX IF NOT EXISTS ix_randevular_emlakci ON randevular (emlakci_id);
            ALTER TABLE randevular DROP CONSTRAINT IF EXISTS ex_randevular_cakisma;
            ALTER TABLE randevular ADD CONSTRAINT ex_randevular_cakisma
                EXCLUDE USING gist (emlakci_id WITH =, tstzrange(baslangic, bitis) WITH &&) WHERE (durum IN ('bekliyor','onaylandi'));
            """);
        await using var komut = baglanti.CreateCommand();
        komut.CommandText = sql.ToString();
        await komut.ExecuteNonQueryAsync();
        log.LogInformation("Veritabanı çoklu emlakçı yapısına güncellendi.");
    }

    /// <summary>Şema güncellemesi: müşterinin aradığı emlak tipi (boş: fark etmez). Kolon zaten varsa hiçbir şey yapmaz.</summary>
    private static async Task ArananTipKolonunuEkleAsync(System.Data.Common.DbConnection baglanti, ILogger log)
    {
        await using (var sorgu = baglanti.CreateCommand())
        {
            sorgu.CommandText = "SELECT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'musteriler' AND column_name = 'aranan_tip')";
            if ((bool)(await sorgu.ExecuteScalarAsync())!) return;
        }
        await using var komut = baglanti.CreateCommand();
        komut.CommandText = "ALTER TABLE musteriler ADD COLUMN IF NOT EXISTS aranan_tip varchar(20) CHECK (aranan_tip IN ('daire','villa','arsa','isyeri'))";
        await komut.ExecuteNonQueryAsync();
        log.LogInformation("Müşterilere aranan emlak tipi kolonu eklendi.");
    }

    /// <summary>
    /// Şema güncellemesi: satış, görüşme ve fiyat geçmişi tablolarını ekler. Yalnızca yeni tablo açar, mevcut veriye dokunmaz.
    /// db/schema.sql'in son bölümüyle aynıdır; tablolar varsa hiçbir şey yapmaz.
    /// </summary>
    private static async Task SatisGorusmeFiyatTablolariniEkleAsync(System.Data.Common.DbConnection baglanti, ILogger log)
    {
        await using (var sorgu = baglanti.CreateCommand())
        {
            sorgu.CommandText = "SELECT to_regclass('public.satislar') IS NOT NULL AND to_regclass('public.gorusmeler') IS NOT NULL AND to_regclass('public.fiyat_gecmisi') IS NOT NULL";
            if ((bool)(await sorgu.ExecuteScalarAsync())!) return;
        }
        await using var komut = baglanti.CreateCommand();
        komut.CommandText = """
            -- Kapatılan satış ve kiralamalar (kazanç takibi). İlan ya da müşteri silinse de kazanç kaydı kalır; bu yüzden başlık ve alıcı adı ayrıca saklanır.
            CREATE TABLE IF NOT EXISTS satislar (
                id               integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                emlakci_id       integer REFERENCES kullanicilar(id) ON DELETE SET NULL,
                ilan_id          integer REFERENCES ilanlar(id) ON DELETE SET NULL,
                ilan_baslik      varchar(200) NOT NULL,
                tur              varchar(20) NOT NULL CHECK (tur IN ('satilik','kiralik')),
                musteri_id       integer REFERENCES musteriler(id) ON DELETE SET NULL,
                alici_ad         varchar(150) NOT NULL,
                alici_telefon    varchar(30),
                liste_fiyati     numeric(16,2) NOT NULL,           -- kapanış anındaki ilan fiyatı
                son_fiyat        numeric(16,2) NOT NULL CHECK (son_fiyat > 0),
                komisyon         numeric(16,2) NOT NULL CHECK (komisyon >= 0),
                tarih            date NOT NULL,                    -- yerel gün (Türkiye)
                "not"            text,
                olusturma_tarihi timestamptz NOT NULL DEFAULT now()
            );
            CREATE INDEX IF NOT EXISTS ix_satislar_emlakci_tarih ON satislar (emlakci_id, tarih);
            CREATE INDEX IF NOT EXISTS ix_satislar_ilan ON satislar (ilan_id);

            -- Müşteriyle yapılan görüşmeler; sonraki_arama doluysa ve hatirlatma_tamam değilse zilde hatırlatılır.
            CREATE TABLE IF NOT EXISTS gorusmeler (
                id               integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                emlakci_id       integer REFERENCES kullanicilar(id) ON DELETE SET NULL,
                musteri_id       integer NOT NULL REFERENCES musteriler(id) ON DELETE CASCADE,
                tur              varchar(20) NOT NULL CHECK (tur IN ('arama','ziyaret','mesaj','not')),
                tarih            timestamptz NOT NULL DEFAULT now(),
                "not"            text,
                sonraki_arama    date,
                hatirlatma_tamam boolean NOT NULL DEFAULT false,
                olusturma_tarihi timestamptz NOT NULL DEFAULT now()
            );
            CREATE INDEX IF NOT EXISTS ix_gorusmeler_musteri ON gorusmeler (musteri_id, tarih);
            CREATE INDEX IF NOT EXISTS ix_gorusmeler_sonraki ON gorusmeler (emlakci_id, sonraki_arama) WHERE NOT hatirlatma_tamam;

            -- İlan fiyatı her değiştiğinde bir satır eklenir (bkz. EmlakDbContext).
            CREATE TABLE IF NOT EXISTS fiyat_gecmisi (
                id         integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                ilan_id    integer NOT NULL REFERENCES ilanlar(id) ON DELETE CASCADE,
                eski_fiyat numeric(16,2) NOT NULL,
                yeni_fiyat numeric(16,2) NOT NULL,
                tarih      timestamptz NOT NULL DEFAULT now()
            );
            CREATE INDEX IF NOT EXISTS ix_fiyat_gecmisi_ilan ON fiyat_gecmisi (ilan_id, tarih);
            """;
        await komut.ExecuteNonQueryAsync();
        log.LogInformation("Satış, görüşme ve fiyat geçmişi tabloları eklendi.");
    }

    /// <summary>
    /// Sahipsiz (emlakci_id boş) kayıtları ilk açılan emlakçı hesabına aktarır. Tek emlakçılı sürümden gelen veriler
    /// böylece kaybolmaz. Henüz hesap yoksa hiçbir şey yapmaz. Aktarılan kayıt sayısını döndürür.
    /// </summary>
    public static async Task<int> SahipsizKayitlariAktarAsync(EmlakDbContext db, CancellationToken ct = default)
    {
        var ilk = await db.Kullanicilar.OrderBy(k => k.Id).Select(k => (int?)k.Id).FirstOrDefaultAsync(ct);
        if (ilk is null) return 0;
        var toplam = 0;
        foreach (var t in SahipliTablolar)
#pragma warning disable EF1002 // tablo adları sabit listeden gelir; kullanıcı girdisi yok
            toplam += await db.Database.ExecuteSqlRawAsync($"UPDATE {t} SET emlakci_id = {ilk.Value} WHERE emlakci_id IS NULL", ct);
#pragma warning restore EF1002
        return toplam;
    }

    /// <summary>Emlakçının hiç çalışma saati yoksa varsayılanı (Pzt-Cmt 09:00-18:00) ekler. SaveChanges çağırmaz.</summary>
    public static async Task CalismaSaatleriniTohumlaAsync(EmlakDbContext db, Kullanici emlakci, CancellationToken ct = default)
    {
        if (emlakci.Id != 0 && await db.MusaitSaatler.IgnoreQueryFilters().AnyAsync(s => s.EmlakciId == emlakci.Id, ct)) return;
        for (int gun = 1; gun <= 6; gun++) // Pzt..Cmt
            db.MusaitSaatler.Add(new MusaitSaat { EmlakciId = emlakci.Id == 0 ? null : emlakci.Id, Baslangic = new TimeOnly(9, 0), Bitis = new TimeOnly(18, 0), GunHaftasi = gun });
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

        await db.SaveChangesAsync();
        // Sahipsiz eski kayıtlar ilk emlakçıya geçer; çalışma saati olmayan emlakçılara varsayılan saatler eklenir.
        var aktarilan = await SahipsizKayitlariAktarAsync(db);
        if (aktarilan > 0) log.LogInformation("{Sayi} sahipsiz kayıt ilk emlakçı hesabına aktarıldı.", aktarilan);
        foreach (var k in await db.Kullanicilar.ToListAsync())
        {
            if (await db.MusaitSaatler.IgnoreQueryFilters().AnyAsync(s => s.EmlakciId == k.Id)) continue;
            await CalismaSaatleriniTohumlaAsync(db, k);
        }
        var ilkEmlakci = await db.Kullanicilar.OrderBy(k => k.Id).Select(k => (int?)k.Id).FirstOrDefaultAsync();

        if (ornekVeri && !await db.Ilanlar.AnyAsync())
        {
            var sahipler = new[]
            {
                new EvSahibi { EmlakciId = ilkEmlakci, AdSoyad = "Mehmet Yıldız", Telefon = "0532 111 22 33", Email = "mehmet@example.com" },
                new EvSahibi { EmlakciId = ilkEmlakci, AdSoyad = "Ayşe Kaya", Telefon = "0533 222 33 44" },
                new EvSahibi { EmlakciId = ilkEmlakci, AdSoyad = "Hasan Demir", Telefon = "0535 333 44 55", Not = "Sadece hafta içi aranabilir." },
            };
            db.EvSahipleri.AddRange(sahipler);

            var sira = 0;
            Ilan I(string baslik, IlanTuru tur, IlanTipi tip, decimal fiyat, string il, string ilce, string mah, string? oda, int m2, int yas, int? kat, IlanDurumu durum = IlanDurumu.Aktif, int sahip = 0) =>
                new()
                {
                    EmlakciId = ilkEmlakci, Baslik = baslik, Tur = tur, Tip = tip, Fiyat = fiyat, Il = il, Ilce = ilce, Mahalle = mah, OdaSayisi = oda,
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
                new Musteri { EmlakciId = ilkEmlakci, AdSoyad = "Ali Veli", Telefon = "0541 100 10 10", ArananTur = IlanTuru.Satilik, MinFiyat = 5_000_000, MaxFiyat = 7_000_000, ArananIl = "İstanbul", ArananIlce = "Kadıköy", MinOda = 3, MaxOda = 4, MinM2 = 120 },
                new Musteri { EmlakciId = ilkEmlakci, AdSoyad = "Zeynep Arslan", Telefon = "0542 200 20 20", ArananTur = IlanTuru.Kiralik, MaxFiyat = 30_000, ArananIl = "İstanbul", MinOda = 2, MaxOda = 3 },
                new Musteri { EmlakciId = ilkEmlakci, AdSoyad = "Can Öztürk", Telefon = "0543 300 30 30", ArananTur = IlanTuru.Satilik, MaxFiyat = 3_000_000, ArananIl = "Ankara", MinOda = 3, MaxOda = 3, MinM2 = 90 },
                new Musteri { EmlakciId = ilkEmlakci, AdSoyad = "Elif Şahin", Telefon = "0544 400 40 40", Email = "elif@example.com", ArananTur = IlanTuru.Satilik, MinFiyat = 10_000_000, ArananIl = "İzmir", ArananIlce = "Çeşme", MinOda = 4 },
                new Musteri { EmlakciId = ilkEmlakci, AdSoyad = "Burak Çelik", Telefon = "0545 500 50 50", ArananTur = IlanTuru.Kiralik, ArananIl = "İzmir", MaxFiyat = 25_000, MinOda = 2, MaxOda = 3, MinM2 = 80 });
        }
        await db.SaveChangesAsync();
    }
}
