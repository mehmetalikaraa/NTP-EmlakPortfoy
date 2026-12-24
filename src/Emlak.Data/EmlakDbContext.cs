using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Emlak.Data;

/// <summary>Enum değerleri veritabanında küçük harfli metin olarak saklanır ('satilik').</summary>
public class KucukHarfEnumConverter<T> : ValueConverter<T, string> where T : struct, Enum
{
    public KucukHarfEnumConverter() : base(v => v.ToString().ToLowerInvariant(), s => Enum.Parse<T>(s, true)) { }
}

public class EmlakDbContext : DbContext
{
    public EmlakDbContext(DbContextOptions<EmlakDbContext> options) : base(options) { }

    /// <summary>
    /// Oturum açmış emlakçı. Doluysa müşteri, ev sahibi, randevu, portföy ve çalışma saati sorguları yalnızca bu emlakçının
    /// kayıtlarını döndürür; kaydederken başka emlakçının kaydını (ilan dahil) değiştirmek <see cref="YetkiHatasi"/> fırlatır.
    /// Boşsa (herkese açık site, kurulum) kapsam uygulanmaz.
    /// </summary>
    public int? AktifEmlakciId { get; set; }

    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<EvSahibi> EvSahipleri => Set<EvSahibi>();
    public DbSet<Ilan> Ilanlar => Set<Ilan>();
    public DbSet<IlanFotografi> IlanFotograflari => Set<IlanFotografi>();
    public DbSet<IlanFotografVerisi> IlanFotografVerileri => Set<IlanFotografVerisi>();
    public DbSet<Musteri> Musteriler => Set<Musteri>();
    public DbSet<Favori> Favoriler => Set<Favori>();
    public DbSet<Goruntulenme> Goruntulenmeler => Set<Goruntulenme>();
    public DbSet<Randevu> Randevular => Set<Randevu>();
    public DbSet<Portfoy> Portfoyler => Set<Portfoy>();
    public DbSet<PortfoyIlani> PortfoyIlanlari => Set<PortfoyIlani>();
    public DbSet<MusaitSaat> MusaitSaatler => Set<MusaitSaat>();
    public DbSet<Satis> Satislar => Set<Satis>();
    public DbSet<Gorusme> Gorusmeler => Set<Gorusme>();
    public DbSet<FiyatDegisimi> FiyatGecmisi => Set<FiyatDegisimi>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<IlanTuru>().HaveConversion<KucukHarfEnumConverter<IlanTuru>>();
        b.Properties<IlanTipi>().HaveConversion<KucukHarfEnumConverter<IlanTipi>>();
        b.Properties<IlanDurumu>().HaveConversion<KucukHarfEnumConverter<IlanDurumu>>();
        b.Properties<GorusmeTuru>().HaveConversion<KucukHarfEnumConverter<GorusmeTuru>>();
        b.Properties<RandevuDurumu>().HaveConversion<KucukHarfEnumConverter<RandevuDurumu>>();
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Kullanici>().HasIndex(x => x.KullaniciAdi).IsUnique();
        m.Entity<IlanFotografVerisi>().HasKey(x => x.FotoId);
        m.Entity<IlanFotografVerisi>().HasOne(x => x.Foto).WithOne().HasForeignKey<IlanFotografVerisi>(x => x.FotoId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<Ilan>().HasOne(x => x.Emlakci).WithMany().HasForeignKey(x => x.EmlakciId).OnDelete(DeleteBehavior.SetNull);
        // Emlakçıya özel kayıtlar: oturum açılmışsa yalnızca kendi kayıtları görünür (ilanlar herkese açıktır, filtrelenmez).
        m.Entity<Musteri>().HasQueryFilter(x => AktifEmlakciId == null || x.EmlakciId == AktifEmlakciId);
        m.Entity<EvSahibi>().HasQueryFilter(x => AktifEmlakciId == null || x.EmlakciId == AktifEmlakciId);
        m.Entity<Randevu>().HasQueryFilter(x => AktifEmlakciId == null || x.EmlakciId == AktifEmlakciId);
        m.Entity<Portfoy>().HasQueryFilter(x => AktifEmlakciId == null || x.EmlakciId == AktifEmlakciId);
        m.Entity<MusaitSaat>().HasQueryFilter(x => AktifEmlakciId == null || x.EmlakciId == AktifEmlakciId);
        m.Entity<Satis>().HasQueryFilter(x => AktifEmlakciId == null || x.EmlakciId == AktifEmlakciId);
        m.Entity<Gorusme>().HasQueryFilter(x => AktifEmlakciId == null || x.EmlakciId == AktifEmlakciId);
        m.Entity<Satis>().HasOne(x => x.Ilan).WithMany().HasForeignKey(x => x.IlanId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Satis>().HasOne<Musteri>().WithMany().HasForeignKey(x => x.MusteriId).OnDelete(DeleteBehavior.SetNull);
        foreach (var ad in new[] { nameof(Satis.ListeFiyati), nameof(Satis.SonFiyat), nameof(Satis.Komisyon) })
            m.Entity<Satis>().Property(ad).HasPrecision(16, 2);
        m.Entity<Gorusme>().HasOne(x => x.Musteri).WithMany().HasForeignKey(x => x.MusteriId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<FiyatDegisimi>().HasOne<Ilan>().WithMany().HasForeignKey(x => x.IlanId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<FiyatDegisimi>().Property(x => x.EskiFiyat).HasPrecision(16, 2);
        m.Entity<FiyatDegisimi>().Property(x => x.YeniFiyat).HasPrecision(16, 2);
        m.Entity<Ilan>().HasIndex(x => x.HerkeseAcikKod).IsUnique();
        m.Entity<Ilan>().Property(x => x.Fiyat).HasPrecision(16, 2);
        // İyimser eşzamanlılık: kayıt okunduktan sonra başkası değiştirdiyse yazma reddedilir (bkz. DegismisKayit).
        // Görüntülenme sayacı bu alanları değiştirmediği için ziyaretler düzenlemeyi engellemez.
        m.Entity<Ilan>().Property(x => x.GuncellemeTarihi).IsConcurrencyToken();
        m.Entity<Randevu>().Property(x => x.Durum).IsConcurrencyToken();
        m.Entity<Ilan>().HasMany(x => x.Fotograflar).WithOne(x => x.Ilan).HasForeignKey(x => x.IlanId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<Ilan>().HasOne(x => x.EvSahibi).WithMany().HasForeignKey(x => x.EvSahibiId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Musteri>().Property(x => x.MinFiyat).HasPrecision(16, 2);
        m.Entity<Musteri>().Property(x => x.MaxFiyat).HasPrecision(16, 2);
        m.Entity<Favori>().HasIndex(x => new { x.IlanId, x.ZiyaretciKodu }).IsUnique();
        m.Entity<Randevu>().HasOne(x => x.Ilan).WithMany().HasForeignKey(x => x.IlanId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<Portfoy>().HasOne(x => x.Musteri).WithMany().HasForeignKey(x => x.MusteriId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Portfoy>().HasMany(x => x.Ilanlar).WithOne().HasForeignKey(x => x.PortfoyId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PortfoyIlani>().HasKey(x => new { x.PortfoyId, x.IlanId });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SahiplikDenetle();
        FiyatDegisimleriniEkle();
        try { return base.SaveChanges(acceptAllChangesOnSuccess); }
        catch (DbUpdateConcurrencyException e) when (IlanVeyaRandevu(e)) { throw DegismisKayit(e); }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        SahiplikDenetle();
        FiyatDegisimleriniEkle();
        try { return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken); }
        catch (DbUpdateConcurrencyException e) when (IlanVeyaRandevu(e)) { throw DegismisKayit(e); }
    }

    private readonly List<FiyatDegisimi> _bekleyenFiyatlar = new();

    /// <summary>
    /// Fiyatı değişen her ilan için aynı kayıt işlemine (transaction) bir fiyat geçmişi satırı ekler; masaüstü ve API buradan geçer.
    /// Önceki kayıt başarısız olduysa o denemenin satırları atılıp yeniden hesaplanır, böylece tekrar denemede çift satır oluşmaz.
    /// </summary>
    private void FiyatDegisimleriniEkle()
    {
        foreach (var f in _bekleyenFiyatlar)
            if (Entry(f) is { State: EntityState.Added } eski) eski.State = EntityState.Detached;
        _bekleyenFiyatlar.Clear();

        ChangeTracker.DetectChanges();
        foreach (var e in ChangeTracker.Entries<Ilan>().Where(e => e.State == EntityState.Modified).ToList())
        {
            var once = Math.Round(e.Property(i => i.Fiyat).OriginalValue, 2);
            var yeni = Math.Round(e.Entity.Fiyat, 2);
            // Satılık ile kiralık arasında geçiş fiyat değişikliği sayılmaz (satış bedeli ile aylık kira karşılaştırılamaz).
            if (once == yeni || e.Property(i => i.Tur).IsModified) continue;
            var degisim = new FiyatDegisimi { IlanId = e.Entity.Id, EskiFiyat = once, YeniFiyat = yeni };
            FiyatGecmisi.Add(degisim);
            _bekleyenFiyatlar.Add(degisim);
        }
    }

    private static bool IlanVeyaRandevu(DbUpdateConcurrencyException e) => e.Entries.Any(x => x.Entity is Ilan or Randevu);

    private static CakismaHatasi DegismisKayit(Exception? ic = null) => new(DegismisKayitMesaji, ic);

    public const string DegismisKayitMesaji = "Bu kayıt siz açtıktan sonra başka bir yerden değiştirildi. Kaybolmaması için kaydedilmedi; listeyi yenileyip tekrar deneyin.";

    /// <summary>
    /// Yazma yetkisinin tek denetim noktası: yeni kayıtlara aktif emlakçıyı sahip olarak yazar, başka emlakçıya ait
    /// kaydın (ve ilanının fotoğraflarının) eklenmesini, değiştirilmesini ya da silinmesini engeller.
    /// </summary>
    private void SahiplikDenetle()
    {
        if (AktifEmlakciId is not { } ben) return;
        ChangeTracker.DetectChanges();
        foreach (var e in ChangeTracker.Entries())
        {
            if (e.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            if (e.Entity is IEmlakciyaAit kayit)
            {
                if (e.State == EntityState.Added)
                {
                    kayit.EmlakciId ??= ben;
                    if (kayit.EmlakciId != ben) throw new YetkiHatasi();
                    continue;
                }
                var onceki = e.Property(nameof(IEmlakciyaAit.EmlakciId)).OriginalValue as int?;
                if (onceki != ben || kayit.EmlakciId != ben) throw new YetkiHatasi();
            }
            else if (e.Entity is IlanFotografi f)
            {
                var ilan = ChangeTracker.Entries<Ilan>().FirstOrDefault(x => x.Entity.Id == f.IlanId && x.Entity.Id != 0)?.Entity;
                if (f.Ilan is { } bagli) ilan = bagli;
                if (ilan is not null && Entry(ilan).State == EntityState.Added) continue; // yeni ilan: sahipliği yukarıda denetlenir
                var sahip = ilan is not null ? ilan.EmlakciId
                    : Ilanlar.AsNoTracking().Where(i => i.Id == f.IlanId).Select(i => i.EmlakciId).FirstOrDefault();
                if (sahip != ben) throw new YetkiHatasi();
            }
        }
    }
}
