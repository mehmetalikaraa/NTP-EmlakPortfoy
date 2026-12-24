using Emlak.Data.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Emlak.Data.Tests;

/// <summary>Satış, görüşme ve fiyat geçmişi tablolarının eski veritabanlarına eklenmesi (schema.sql ile aynı sonucu vermeli).</summary>
public class YeniTablolarTestleri : VeritabaniTestiTabani
{
    public YeniTablolarTestleri(VeritabaniFixture vt) : base(vt) { }

    private const string KolonSorgusu =
        "SELECT table_name || '.' || column_name || ' ' || data_type || ' ' || is_nullable || ' ' || coalesce(column_default, '') AS \"Value\" " +
        "FROM information_schema.columns WHERE table_schema = 'public' AND table_name IN ('satislar','gorusmeler','fiyat_gecmisi') ORDER BY 1";

    [Fact]
    public async Task Eski_veritabanina_tablolar_eklenir_ve_kayitlar_korunur()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var db = Kapsam.Db;
        var temiz = await db.Database.SqlQueryRaw<string>(KolonSorgusu).ToListAsync();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE satislar, gorusmeler, fiyat_gecmisi");

        await VeritabaniHazirlayici.SemaUygulaAsync(db, NullLogger.Instance);
        await VeritabaniHazirlayici.SemaUygulaAsync(db, NullLogger.Instance); // ikinci açılış da sorunsuz

        Assert.NotEmpty(temiz);
        Assert.Equal(temiz, await db.Database.SqlQueryRaw<string>(KolonSorgusu).ToListAsync());
        Assert.Equal(ilan.Id, (await Kapsam.Ilanlar.GetirAsync(ilan.Id)).Id);
    }
}
