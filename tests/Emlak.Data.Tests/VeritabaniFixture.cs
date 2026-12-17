using System.Text.Json;
using Emlak.Data;
using Emlak.Data.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Emlak.Data.Tests;

/// <summary>
/// Gerçek PostgreSQL'e karşı çalışır. Bağlantı: EMLAK_TEST_DB ortam değişkeni; yoksa src/Emlak.Api/appsettings.Development.json
/// içindeki bağlantı dizesi kullanılır (veritabanı adı emlak_test yapılır). API testleriyle aynı anda çalışırken çakışmamak için
/// bu proje "&lt;ad&gt;_data" adlı ayrı bir veritabanı kullanır (yoksa oluşturulur) ve şeması başlangıçta sıfırlanır.
/// </summary>
public class VeritabaniFixture : IDisposable
{
    public string Baglanti { get; }
    public ServisFabrikasi Fabrika { get; }

    public VeritabaniFixture()
    {
        var taban = new NpgsqlConnectionStringBuilder(TabanBaglantiBul());
        var hedefAd = taban.Database + "_data";
        VeritabaniOlustur(taban, hedefAd);
        taban.Database = hedefAd;
        Baglanti = taban.ToString();

        using (var c = new NpgsqlConnection(Baglanti))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "DROP SCHEMA public CASCADE; CREATE SCHEMA public;";
            cmd.ExecuteNonQuery();
        }
        Fabrika = new ServisFabrikasi(Baglanti, Path.Combine(Path.GetTempPath(), "emlak-data-test-" + Guid.NewGuid().ToString("N")));
        using var db = Fabrika.ContextFactory.CreateDbContext();
        VeritabaniHazirlayici.SemaUygulaAsync(db, NullLogger.Instance).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Tüm tabloları boşaltır, bir test emlakçısı açar (varsayılan çalışma saatleri Pzt-Cmt 09-18 ile) ve fabrikayı
    /// bu emlakçı adına oturum açmış hale getirir.
    /// </summary>
    public async Task SifirlaAsync()
    {
        Fabrika.AktifEmlakciId = null;
        await using var db = Fabrika.ContextFactory.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE kullanicilar, ev_sahipleri, ilanlar, ilan_fotograflari, musteriler, favoriler, goruntulenmeler, randevular, portfoyler, portfoy_ilanlari, musait_saatler RESTART IDENTITY CASCADE");
        await VeritabaniHazirlayici.TohumlaAsync(db, null, false, NullLogger.Instance);
        Fabrika.AktifEmlakciId = (await EmlakciAcAsync("emlakci1", "Birinci Emlakçı")).Id;
    }

    /// <summary>Yeni bir emlakçı hesabı açar (oturum değiştirmez).</summary>
    public async Task<Emlak.Data.Models.Kullanici> EmlakciAcAsync(string kullaniciAdi, string adSoyad)
    {
        await using var db = Fabrika.ContextFactory.CreateDbContext();
        return await new HesapServisi(db).KayitOlAsync(new Emlak.Shared.KayitDto
        { KullaniciAdi = kullaniciAdi, Sifre = "sifre123", AdSoyad = adSoyad, Telefon = "0532 000 00 0" + kullaniciAdi[^1] });
    }

    private static string TabanBaglantiBul()
    {
        var env = Environment.GetEnvironmentVariable("EMLAK_TEST_DB");
        if (!string.IsNullOrWhiteSpace(env)) return env;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var f = Path.Combine(d.FullName, "src", "Emlak.Api", "appsettings.Development.json");
            if (!File.Exists(f)) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            var cs = doc.RootElement.GetProperty("ConnectionStrings").GetProperty("Default").GetString()!;
            return new NpgsqlConnectionStringBuilder(cs) { Database = "emlak_test" }.ToString();
        }
        throw new InvalidOperationException("Test veritabanı bağlantısı bulunamadı: EMLAK_TEST_DB ortam değişkenini ayarlayın.");
    }

    private static void VeritabaniOlustur(NpgsqlConnectionStringBuilder taban, string ad)
    {
        var yonetim = new NpgsqlConnectionStringBuilder(taban.ToString()) { Database = "postgres", Pooling = false };
        using var c = new NpgsqlConnection(yonetim.ToString());
        c.Open();
        using var sorgu = c.CreateCommand();
        sorgu.CommandText = "SELECT 1 FROM pg_database WHERE datname = @ad";
        sorgu.Parameters.AddWithValue("ad", ad);
        if (sorgu.ExecuteScalar() is not null) return;
        using var olustur = c.CreateCommand();
        olustur.CommandText = $"CREATE DATABASE \"{ad.Replace("\"", "")}\"";
        olustur.ExecuteNonQuery();
    }

    public void Dispose() { }
}

[CollectionDefinition("veritabani")]
public class VeritabaniKoleksiyonu : ICollectionFixture<VeritabaniFixture> { }

/// <summary>Her test öncesi veritabanını sıfırlayan taban sınıf; aynı koleksiyondaki testler sırayla çalışır.</summary>
[Collection("veritabani")]
public abstract class VeritabaniTestiTabani : IAsyncLifetime
{
    protected VeritabaniFixture Vt { get; }
    protected ServisKapsami Kapsam { get; private set; } = null!;

    protected VeritabaniTestiTabani(VeritabaniFixture vt) { Vt = vt; }

    public async Task InitializeAsync() { await Vt.SifirlaAsync(); Kapsam = Vt.Fabrika.Olustur(); }
    public Task DisposeAsync() { Kapsam.Dispose(); return Task.CompletedTask; }

    protected static Emlak.Shared.IlanKaydetDto YeniIlan(string baslik = "Test İlanı", decimal fiyat = 2_000_000, string il = "İstanbul", string ilce = "Kadıköy",
        string? oda = "3+1", int m2 = 120, Emlak.Shared.IlanTuru tur = Emlak.Shared.IlanTuru.Satilik) => new()
    {
        Baslik = baslik, Tur = tur, Tip = Emlak.Shared.IlanTipi.Daire, Fiyat = fiyat, Il = il, Ilce = ilce, OdaSayisi = oda, M2 = m2
    };
}
