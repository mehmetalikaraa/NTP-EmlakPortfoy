using Emlak.Data.Repositories;
using Emlak.Data.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Emlak.Data;

/// <summary>DbContext seçeneklerinin tek kaynağı (Npgsql + snake_case); API ve masaüstü aynısını kullanır.</summary>
public static class EmlakDbAyarlari
{
    public static DbContextOptionsBuilder<EmlakDbContext> Olustur(string baglanti) =>
        (DbContextOptionsBuilder<EmlakDbContext>)Yapilandir(new DbContextOptionsBuilder<EmlakDbContext>(), baglanti);

    public static DbContextOptionsBuilder Yapilandir(DbContextOptionsBuilder b, string baglanti) =>
        b.UseNpgsql(baglanti).UseSnakeCaseNamingConvention();
}

/// <summary>
/// Bağlantı dizesini Npgsql biçimine getirir. Neon/Supabase gibi bulut sağlayıcıların verdiği
/// "postgresql://kullanici:parola@sunucu/veritabani?sslmode=require" adresleri de kabul edilir.
/// </summary>
public static class BaglantiDizesi
{
    public static string Duzelt(string baglanti)
    {
        var b = baglanti.Trim();
        if (!b.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) && !b.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return b;
        var uri = new Uri(b);
        var kullanici = uri.UserInfo.Split(':', 2);
        var n = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(kullanici[0]),
            Password = kullanici.Length > 1 ? Uri.UnescapeDataString(kullanici[1]) : null,
            // Bulut veritabanları şifreli bağlantı ister.
            SslMode = Npgsql.SslMode.Require,
        };
        foreach (var parca in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = parca.Split('=', 2);
            if (kv.Length == 2 && kv[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase)
                && Enum.TryParse<Npgsql.SslMode>(kv[1].Replace("-", ""), true, out var mod))
                n.SslMode = mod;
        }
        return n.ConnectionString;
    }
}

/// <summary>Bağlantı dizesinden her çağrıda yeni EmlakDbContext üreten IDbContextFactory.</summary>
public sealed class EmlakDbContextFactory : IDbContextFactory<EmlakDbContext>
{
    private readonly DbContextOptions<EmlakDbContext> _opsiyon;

    public EmlakDbContextFactory(string baglanti)
    {
        if (string.IsNullOrWhiteSpace(baglanti)) throw new ArgumentException("Bağlantı dizesi boş olamaz.", nameof(baglanti));
        _opsiyon = EmlakDbAyarlari.Olustur(BaglantiDizesi.Duzelt(baglanti)).Options;
    }

    public EmlakDbContext CreateDbContext() => new(_opsiyon);
}

/// <summary>Bir iş birimi: tek DbContext'i paylaşan servis seti. Kullanım bitince Dispose edilir.</summary>
public sealed class ServisKapsami : IDisposable
{
    public EmlakDbContext Db { get; }
    public IIlanServisi Ilanlar { get; }
    public IMusteriServisi Musteriler { get; }
    public IEvSahibiServisi EvSahipleri { get; }
    public IRandevuServisi Randevular { get; }
    public IPanelServisi Panel { get; }
    public IPortfoyServisi Portfoy { get; }
    public HesapServisi Hesaplar { get; }
    public ISatisServisi Satislar { get; }
    public IGorusmeServisi Gorusmeler { get; }

    internal ServisKapsami(EmlakDbContext db, IIlanServisi i, IMusteriServisi m, IEvSahibiServisi e, IRandevuServisi r, IPanelServisi p, IPortfoyServisi pf, TimeProvider zaman)
    { Db = db; Ilanlar = i; Musteriler = m; EvSahipleri = e; Randevular = r; Panel = p; Portfoy = pf; Hesaplar = new HesapServisi(db);
      Satislar = new SatisServisi(db, i, zaman); Gorusmeler = new GorusmeServisi(db, zaman); }

    /// <summary>Bu kapsamın emlakçısı (oturum açılmamışsa null).</summary>
    public int? AktifEmlakciId => Db.AktifEmlakciId;

    public void Dispose() => Db.Dispose();
}

/// <summary>
/// Basit composition kökü: bağlantı dizesinden servis grafiğini kurar (DI konteyneri gerektirmez; WinForms için).
/// Her Olustur() çağrısı yeni bir DbContext + o context'e bağlı repository/servisler verir.
/// </summary>
public sealed class ServisFabrikasi
{
    private readonly EslestirmeServisi _eslestirme = new();
    private readonly PortfoyPdfServisi _pdf;
    private readonly TimeProvider _zaman;

    public IDbContextFactory<EmlakDbContext> ContextFactory { get; }

    /// <summary>Bağlantı dizesi (fotoğrafları veritabanından okuyan depolama için).</summary>
    public string Baglanti { get; }

    /// <summary>
    /// Oturum açmış emlakçı. Girişten sonra atanır; bundan sonra üretilen her kapsam yalnızca bu emlakçının
    /// özel kayıtlarını görür ve başkasının kaydını değiştiremez (bkz. <see cref="EmlakDbContext.AktifEmlakciId"/>).
    /// </summary>
    public int? AktifEmlakciId { get; set; }

    /// <param name="depolamaYolu">Fotoğrafların bulunduğu kök klasör (PDF için). Boşsa kullanıcı veri klasörü.</param>
    public ServisFabrikasi(string baglanti, string? depolamaYolu = null, TimeProvider? zaman = null)
    {
        ContextFactory = new EmlakDbContextFactory(baglanti);
        Baglanti = BaglantiDizesi.Duzelt(baglanti);
        _zaman = zaman ?? TimeProvider.System;
        var yol = string.IsNullOrWhiteSpace(depolamaYolu)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Emlak", "yuklemeler")
            : depolamaYolu;
        _pdf = new PortfoyPdfServisi(new DosyaDepolama(new DepolamaAyarlari { Yol = yol }).VeritabanindanOku(baglanti));
    }

    public ServisKapsami Olustur()
    {
        var db = ContextFactory.CreateDbContext();
        db.AktifEmlakciId = AktifEmlakciId;
        IIlanRepository ilan = new IlanRepository(db);
        IMusteriRepository musteri = new MusteriRepository(db);
        IEvSahibiRepository sahip = new EvSahibiRepository(db);
        IRandevuRepository randevu = new RandevuRepository(db);
        IPortfoyRepository portfoy = new PortfoyRepository(db);
        return new ServisKapsami(db,
            new IlanServisi(ilan, sahip, randevu, _zaman),
            new MusteriServisi(musteri),
            new EvSahibiServisi(sahip),
            new RandevuServisi(randevu, ilan, musteri, db, _zaman),
            new PanelServisi(db, randevu, _zaman),
            new PortfoyServisi(musteri, ilan, portfoy, _eslestirme, _pdf, _zaman), _zaman);
    }
}

public static class EmlakServisKayitlari
{
    /// <summary>
    /// Repository ve servisleri (scoped) kaydeder. Önceden EmlakDbContext (veya AddDbContextFactory), TimeProvider,
    /// EslestirmeServisi, DosyaDepolama ve PortfoyPdfServisi kayıtlı olmalı; eksik olanlar için varsayılan eklenir.
    /// </summary>
    public static IServiceCollection AddEmlakServisleri(this IServiceCollection s)
    {
        s.TryAddSingleton(TimeProvider.System);
        s.TryAddSingleton<EslestirmeServisi>();
        s.AddScoped<IIlanRepository, IlanRepository>();
        s.AddScoped<IMusteriRepository, MusteriRepository>();
        s.AddScoped<IEvSahibiRepository, EvSahibiRepository>();
        s.AddScoped<IRandevuRepository, RandevuRepository>();
        s.AddScoped<IPortfoyRepository, PortfoyRepository>();
        s.AddScoped<IIlanServisi, IlanServisi>();
        s.AddScoped<IMusteriServisi, MusteriServisi>();
        s.AddScoped<IEvSahibiServisi, EvSahibiServisi>();
        s.AddScoped<IRandevuServisi, RandevuServisi>();
        s.AddScoped<IPanelServisi, PanelServisi>();
        s.AddScoped<IPortfoyServisi, PortfoyServisi>();
        s.AddScoped<IVitrinServisi, VitrinServisi>();
        s.AddScoped<HesapServisi>();
        s.AddScoped<ISatisServisi, SatisServisi>();
        s.AddScoped<IGorusmeServisi, GorusmeServisi>();
        return s;
    }
}
