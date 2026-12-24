using Emlak.Data.Hatalar;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Services;

/// <summary>Bir ilan için fiyat karşılaştırması ve ilgi/randevu performansını veritabanından toplayıp <see cref="IlanAnalizci"/> ile değerlendirir.</summary>
public class IlanAnaliziServisi
{
    private readonly EmlakDbContext _db;
    private readonly TimeProvider _zaman;

    public IlanAnaliziServisi(EmlakDbContext db, TimeProvider? zaman = null) { _db = db; _zaman = zaman ?? TimeProvider.System; }

    public async Task<IlanAnalizi> AnalizEtAsync(int ilanId, CancellationToken ct = default)
    {
        var ilan = await _db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.Id == ilanId, ct)
            ?? throw new KayitBulunamadiHatasi("İlan", ilanId);

        var benzerAdaylar = await _db.Ilanlar.AsNoTracking()
            .Where(i => i.Id != ilanId && i.Durum == IlanDurumu.Aktif && i.Tur == ilan.Tur && i.Tip == ilan.Tip)
            .ToListAsync(ct);

        var favori = await _db.Favoriler.CountAsync(f => f.IlanId == ilanId, ct);
        // Reddedilen ve iptal edilen talepler "ilgi" sayılmaz.
        var randevu = await _db.Randevular.CountAsync(r => r.IlanId == ilanId
            && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi), ct);

        // Fiyat geçmişi ilan sahibine özeldir; başka emlakçının ilanı analiz edilirken özete girmez.
        var fiyatlar = _db.AktifEmlakciId is { } ben && ilan.EmlakciId == ben
            ? await new FiyatGecmisiServisi(_db).ListeleAsync(ilanId, ct) : new();

        return IlanAnalizci.Analiz(ilan, benzerAdaylar, ilan.GoruntulenmeSayisi, favori, randevu, _zaman.GetUtcNow().UtcDateTime)
            with { FiyatDegisimleri = fiyatlar };
    }
}
