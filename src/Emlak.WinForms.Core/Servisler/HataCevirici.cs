using Emlak.Data.Hatalar;
using Emlak.WinForms.Core.Bicim;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Emlak.WinForms.Core.Servisler;

/// <summary>İstisnaları kullanıcıya gösterilecek anlamlı Türkçe mesaja çevirir (teknik ayrıntı sızdırmaz).</summary>
public static class HataCevirici
{
    public static string Cevir(Exception hata)
    {
        ArgumentNullException.ThrowIfNull(hata);
        return hata switch
        {
            FormHatasi f => f.Message,
            DogrulamaHatasi d => d.Message,
            CakismaHatasi c => string.IsNullOrWhiteSpace(c.Message) ? "Bu kayıt başka bir kayıtla çakışıyor." : c.Message,
            KayitBulunamadiHatasi k => $"{k.Message} Başka bir kullanıcı silmiş olabilir; listeyi yenileyin.",
            GecersizIslemHatasi g => g.Message,
            EmlakHatasi e => e.Message,
            OperationCanceledException => "İşlem iptal edildi.",
            PostgresException p => PostgresMesaji(p),
            DbUpdateException u when u.InnerException is PostgresException ip => PostgresMesaji(ip),
            DbUpdateConcurrencyException => "Kayıt başka biri tarafından değiştirilmiş. Listeyi yenileyip tekrar deneyin.",
            NpgsqlException or TimeoutException => "Veritabanına bağlanılamadı. Bağlantı ayarlarını ve PostgreSQL sunucusunu kontrol edin.",
            IOException io => $"Dosya işlemi başarısız: {io.Message}",
            UnauthorizedAccessException => "Dosya veya klasöre erişim izni yok.",
            _ => "Beklenmeyen bir hata oluştu: " + hata.Message
        };
    }

    private static string PostgresMesaji(PostgresException p) => p.SqlState switch
    {
        PostgresErrorCodes.ForeignKeyViolation => "Bu kayıt başka kayıtlarla ilişkili olduğu için işlem yapılamadı.",
        PostgresErrorCodes.UniqueViolation => "Aynı değere sahip bir kayıt zaten var.",
        PostgresErrorCodes.ExclusionViolation => "Bu saat aralığında başka bir randevu var.",
        PostgresErrorCodes.InvalidPassword => "Kullanıcı adı veya parola hatalı.",
        PostgresErrorCodes.InvalidCatalogName => "Belirtilen veritabanı bulunamadı.",
        PostgresErrorCodes.InsufficientPrivilege => "Veritabanı kullanıcısının bu işlem için yetkisi yok.",
        _ => "Veritabanı hatası oluştu: " + p.MessageText
    };
}
