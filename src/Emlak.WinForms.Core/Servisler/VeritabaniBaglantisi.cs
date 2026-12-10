using Emlak.Data;
using Emlak.Data.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Emlak.WinForms.Core.Servisler;

/// <summary>Bağlantı denemesi ve şema hazırlığı (arayüzden bağımsız; hatalar Türkçe mesaja çevrilir).</summary>
public static class VeritabaniBaglantisi
{
    /// <summary>Gerçekten bağlantı açar. Başarısızsa (false, Türkçe açıklama) döner; istisna fırlatmaz.</summary>
    public static async Task<(bool Basarili, string Mesaj)> DeneAsync(string baglantiDizesi, CancellationToken ct = default)
    {
        try
        {
            using var db = new EmlakDbContextFactory(baglantiDizesi).CreateDbContext();
            await db.Database.OpenConnectionAsync(ct);
            await db.Database.CloseConnectionAsync();
            return (true, "Bağlantı başarılı.");
        }
        catch (Exception e)
        {
            return (false, HataCevirici.Cevir(e));
        }
    }

    /// <summary>Tablolar yoksa şemayı kurar; çalışma saatlerini tohumlar. Örnek veri yalnızca istenirse eklenir.</summary>
    public static async Task HazirlaAsync(ServisFabrikasi fabrika, bool ornekVeri, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fabrika);
        using var db = fabrika.ContextFactory.CreateDbContext();
        await VeritabaniHazirlayici.SemaUygulaAsync(db, NullLogger.Instance);
        // Admin şifresi verilmez: WinForms uygulaması kullanıcı girişi istemez; yalnızca çalışma saatleri (ve isteğe bağlı örnek veri) tohumlanır.
        await VeritabaniHazirlayici.TohumlaAsync(db, null, ornekVeri, NullLogger.Instance);
    }
}
