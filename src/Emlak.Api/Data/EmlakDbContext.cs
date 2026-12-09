using Emlak.Api.Models;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Emlak.Api.Data;

/// <summary>Enum değerleri veritabanında küçük harfli metin olarak saklanır ('satilik').</summary>
public class KucukHarfEnumConverter<T> : ValueConverter<T, string> where T : struct, Enum
{
    public KucukHarfEnumConverter() : base(v => v.ToString().ToLowerInvariant(), s => Enum.Parse<T>(s, true)) { }
}

public class EmlakDbContext : DbContext
{
    public EmlakDbContext(DbContextOptions<EmlakDbContext> options) : base(options) { }

    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<EvSahibi> EvSahipleri => Set<EvSahibi>();
    public DbSet<Ilan> Ilanlar => Set<Ilan>();
    public DbSet<IlanFotografi> IlanFotograflari => Set<IlanFotografi>();
    public DbSet<Musteri> Musteriler => Set<Musteri>();
    public DbSet<Favori> Favoriler => Set<Favori>();
    public DbSet<Goruntulenme> Goruntulenmeler => Set<Goruntulenme>();
    public DbSet<Randevu> Randevular => Set<Randevu>();
    public DbSet<Portfoy> Portfoyler => Set<Portfoy>();
    public DbSet<PortfoyIlani> PortfoyIlanlari => Set<PortfoyIlani>();
    public DbSet<MusaitSaat> MusaitSaatler => Set<MusaitSaat>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<IlanTuru>().HaveConversion<KucukHarfEnumConverter<IlanTuru>>();
        b.Properties<IlanTipi>().HaveConversion<KucukHarfEnumConverter<IlanTipi>>();
        b.Properties<IlanDurumu>().HaveConversion<KucukHarfEnumConverter<IlanDurumu>>();
        b.Properties<RandevuDurumu>().HaveConversion<KucukHarfEnumConverter<RandevuDurumu>>();
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Kullanici>().HasIndex(x => x.KullaniciAdi).IsUnique();
        m.Entity<Ilan>().HasIndex(x => x.HerkeseAcikKod).IsUnique();
        m.Entity<Ilan>().Property(x => x.Fiyat).HasPrecision(16, 2);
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
}
