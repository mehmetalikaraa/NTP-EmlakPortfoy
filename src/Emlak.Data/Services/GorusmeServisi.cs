using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Services;

public class GorusmeServisi : IGorusmeServisi
{
    private readonly EmlakDbContext _db;
    private readonly TimeProvider _zaman;

    public GorusmeServisi(EmlakDbContext db, TimeProvider zaman) { _db = db; _zaman = zaman; }

    private DateTime Simdi => _zaman.GetUtcNow().UtcDateTime;

    public async Task<List<Gorusme>> ListeleAsync(int musteriId, CancellationToken ct = default)
    {
        await MusteriGetirAsync(musteriId, ct);
        return await _db.Gorusmeler.AsNoTracking().Include(g => g.Musteri).Where(g => g.MusteriId == musteriId)
            .OrderByDescending(g => g.Tarih).ThenByDescending(g => g.Id).ToListAsync(ct);
    }

    public async Task<Gorusme> EkleAsync(int musteriId, GorusmeKaydetDto dto, CancellationToken ct = default)
    {
        Dogrulayici.Dogrula(dto);
        if (!Enum.IsDefined(dto.Tur)) throw new DogrulamaHatasi("Görüşme türü geçersiz.");
        var simdi = Simdi;
        var tarih = dto.Tarih is { } t ? Zaman.UtcDuzelt(t) : simdi;
        // Küçük pay: istemci ile sunucu saatleri birkaç dakika farklı olabilir.
        if (tarih > simdi.AddMinutes(5)) throw new DogrulamaHatasi("Görüşme tarihi ileri bir zaman olamaz.");
        if (dto.SonrakiArama < Zaman.YerelTarih(simdi)) throw new DogrulamaHatasi("Sonraki arama tarihi geçmişte olamaz.");
        var not = string.IsNullOrWhiteSpace(dto.Not) ? null : dto.Not.Trim();
        if (dto.Tur == GorusmeTuru.Not && not is null) throw new DogrulamaHatasi("Not boş olamaz.");

        var musteri = await MusteriGetirAsync(musteriId, ct);
        // Müşteriyle yeniden görüşüldü: eski hatırlatmalar kapanır, varsa yeni arama günü geçerli olur (tek kayıt işlemi).
        foreach (var acik in await _db.Gorusmeler.Where(g => g.MusteriId == musteriId && g.SonrakiArama != null && !g.HatirlatmaTamam).ToListAsync(ct))
            acik.HatirlatmaTamam = true;
        var yeni = new Gorusme { MusteriId = musteriId, Musteri = musteri, Tur = dto.Tur, Tarih = tarih, Not = not, SonrakiArama = dto.SonrakiArama, OlusturmaTarihi = simdi };
        _db.Gorusmeler.Add(yeni);
        await _db.SaveChangesAsync(ct);
        return yeni;
    }

    public async Task SilAsync(int id, CancellationToken ct = default)
    {
        _db.Gorusmeler.Remove(await GetirAsync(id, ct));
        await _db.SaveChangesAsync(ct);
    }

    public Task<List<Gorusme>> BekleyenAramalarAsync(CancellationToken ct = default)
    {
        var bugun = Zaman.YerelTarih(Simdi);
        return _db.Gorusmeler.AsNoTracking().Include(g => g.Musteri)
            .Where(g => !g.HatirlatmaTamam && g.SonrakiArama != null && g.SonrakiArama <= bugun)
            .OrderBy(g => g.SonrakiArama).ThenBy(g => g.Id).ToListAsync(ct);
    }

    public async Task HatirlatmaTamamlaAsync(int id, CancellationToken ct = default)
    {
        (await GetirAsync(id, ct)).HatirlatmaTamam = true;
        await _db.SaveChangesAsync(ct);
    }

    // Sorgu filtresi başka emlakçının kayıtlarını gizler; onlar da "bulunamadı" sayılır.
    private async Task<Gorusme> GetirAsync(int id, CancellationToken ct) =>
        await _db.Gorusmeler.FirstOrDefaultAsync(g => g.Id == id, ct) ?? throw new KayitBulunamadiHatasi("Görüşme", id);

    private async Task<Musteri> MusteriGetirAsync(int id, CancellationToken ct) =>
        await _db.Musteriler.FirstOrDefaultAsync(m => m.Id == id, ct) ?? throw new KayitBulunamadiHatasi("Müşteri", id);
}

public static class GorusmeEslemesi
{
    public static GorusmeDto ToDto(this Gorusme g) => new(g.Id, g.MusteriId, g.Musteri?.AdSoyad, g.Musteri?.Telefon, g.Tur,
        DateTime.SpecifyKind(g.Tarih, DateTimeKind.Utc), g.Not, g.SonrakiArama, g.HatirlatmaTamam);
}
