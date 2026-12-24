using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Services;

/// <summary>Sitede gösterilen "fiyat düştü" bilgisi.</summary>
public sealed record FiyatDususu(decimal EskiFiyat, int Yuzde);

/// <summary>Fiyat geçmişinin saf kuralları (veritabanına dokunmaz).</summary>
public static class FiyatKurallari
{
    public const int EtiketGunu = 30;

    /// <summary>
    /// Son değişiklik bir düşüşse ve son <see cref="EtiketGunu"/> gün içindeyse eski fiyatı ve yüzdeyi döndürür, yoksa null.
    /// Eski fiyat, düşüşten önceki 30 günde geçerli olan en düşük fiyattır: fiyatı önce yükseltip sonra
    /// indirerek yapay indirim gösterilemez. %1'in altındaki düşüşler etiket almaz.
    /// </summary>
    public static FiyatDususu? Dusus(decimal guncelFiyat, IEnumerable<FiyatDegisimi> degisimler, DateTime simdiUtc)
    {
        var sirali = Sirala(degisimler);
        if (sirali.Count == 0) return null;
        var son = sirali[0];
        // Son kayıt bugünkü fiyatla uyuşmuyorsa (ör. tür değişmiş) geçmiş bu fiyatı anlatmıyordur.
        if (son.YeniFiyat != guncelFiyat || son.YeniFiyat >= son.EskiFiyat || son.Tarih < simdiUtc.AddDays(-EtiketGunu)) return null;

        var eski = sirali.Where(d => d.Tarih >= son.Tarih.AddDays(-EtiketGunu)).Min(d => d.EskiFiyat);
        var yuzde = Yuzde(eski, guncelFiyat);
        return yuzde <= -1 ? new FiyatDususu(eski, -yuzde) : null;
    }

    /// <summary>Yeniden eskiye.</summary>
    public static List<FiyatDegisimi> Sirala(IEnumerable<FiyatDegisimi> degisimler) =>
        degisimler.OrderByDescending(d => d.Tarih).ThenByDescending(d => d.Id).ToList();

    /// <summary>Değişim yüzdesi (düşüş negatif), tam sayıya yuvarlanmış.</summary>
    public static int Yuzde(decimal eski, decimal yeni) =>
        eski <= 0 ? 0 : (int)Math.Clamp(Math.Round((yeni - eski) / eski * 100, MidpointRounding.AwayFromZero), int.MinValue, int.MaxValue);
}

/// <summary>Bir ilanın tüm fiyat geçmişi. Yalnızca ilanın sahibi görebilir; site yalnızca "fiyat düştü" etiketini gösterir.</summary>
public class FiyatGecmisiServisi
{
    private readonly EmlakDbContext _db;
    public FiyatGecmisiServisi(EmlakDbContext db) { _db = db; }

    /// <summary>Yeniden eskiye. İlan başka emlakçınınsa <see cref="YetkiHatasi"/>.</summary>
    public async Task<List<FiyatDegisimi>> ListeleAsync(int ilanId, CancellationToken ct = default)
    {
        var ilan = await _db.Ilanlar.AsNoTracking().Where(i => i.Id == ilanId).Select(i => new { i.EmlakciId }).FirstOrDefaultAsync(ct)
            ?? throw new KayitBulunamadiHatasi("İlan", ilanId);
        if (_db.AktifEmlakciId is not { } ben || ilan.EmlakciId != ben) throw new YetkiHatasi();
        return FiyatKurallari.Sirala(await _db.FiyatGecmisi.AsNoTracking().Where(f => f.IlanId == ilanId).ToListAsync(ct));
    }
}
