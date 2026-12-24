using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Services;

/// <summary>Komisyon önerisi ve kapanış durumu kuralları (masaüstü formu ile servis ortak kullanır).</summary>
public static class KomisyonHesabi
{
    public const decimal SatisOrani = 0.02m;

    /// <summary>Satışta son fiyatın %2'si, kiralamada bir aylık kira. Kullanıcı değiştirebilir.</summary>
    public static decimal Oner(IlanTuru tur, decimal sonFiyat) =>
        tur == IlanTuru.Satilik ? Math.Round(sonFiyat * SatisOrani, 0, MidpointRounding.AwayFromZero) : sonFiyat;

    public static IlanDurumu KapanisDurumu(IlanTuru tur) => tur == IlanTuru.Satilik ? IlanDurumu.Satildi : IlanDurumu.Kiralandi;
}

public static class SatisEslemeleri
{
    public static SatisDto ToDto(this Satis s) => new(s.Id, s.IlanId, s.IlanBaslik, s.Tur, s.MusteriId, s.AliciAd, s.AliciTelefon,
        s.ListeFiyati, s.SonFiyat, s.Komisyon, s.Tarih, s.Not);
}

public class SatisServisi : ISatisServisi
{
    private readonly EmlakDbContext _db;
    private readonly IIlanServisi _ilanlar;
    private readonly TimeProvider _zaman;

    public SatisServisi(EmlakDbContext db, IIlanServisi ilanlar, TimeProvider zaman) { _db = db; _ilanlar = ilanlar; _zaman = zaman; }

    private DateOnly Bugun => Zaman.YerelTarih(_zaman.GetUtcNow().UtcDateTime);

    public async Task<Satis> KapatAsync(SatisKapatDto dto, CancellationToken ct = default)
    {
        Dogrulayici.Dogrula(dto);
        if (dto.Tarih == default) throw new DogrulamaHatasi("Kapanış tarihi gerekli.");
        if (dto.Tarih > Bugun) throw new DogrulamaHatasi("Kapanış tarihi gelecekte olamaz.");
        if (dto.MusteriId is { } musteriId && !await _db.Musteriler.AnyAsync(m => m.Id == musteriId, ct))
            throw new DogrulamaHatasi("Müşteri bulunamadı.");

        await using var islem = await _db.Database.BeginTransactionAsync(ct);
        var ilan = await KilitleAsync(dto.IlanId, ct) ?? throw new KayitBulunamadiHatasi("İlan", dto.IlanId);
        if (_db.AktifEmlakciId is not { } ben || ilan.EmlakciId != ben) throw new YetkiHatasi();
        if (Kapali(ilan.Durum) && await _db.Satislar.AnyAsync(s => s.IlanId == ilan.Id, ct))
            throw new CakismaHatasi("Bu ilanın satış kaydı zaten var. Önce Kazanç sayfasından o kaydı geri alın.");

        var satis = new Satis
        {
            EmlakciId = ben, IlanId = ilan.Id, IlanBaslik = ilan.Baslik, Tur = ilan.Tur, MusteriId = dto.MusteriId,
            AliciAd = dto.AliciAd.Trim(), AliciTelefon = Bos(dto.AliciTelefon), ListeFiyati = ilan.Fiyat, SonFiyat = dto.SonFiyat,
            Komisyon = dto.Komisyon, Tarih = dto.Tarih, Not = Bos(dto.Not)
        };
        _db.Satislar.Add(satis);
        await _db.SaveChangesAsync(ct);
        // Durum tek yerden değişir; ilan kapanınca çalışan diğer kurallar (açık randevular vb.) burada da geçerli olur.
        var yeniDurum = KomisyonHesabi.KapanisDurumu(ilan.Tur);
        if (ilan.Durum != yeniDurum) await _ilanlar.DurumDegistirAsync(ilan.Id, yeniDurum, ct);
        await islem.CommitAsync(ct);
        return satis;
    }

    public async Task GeriAlAsync(int id, CancellationToken ct = default)
    {
        await using var islem = await _db.Database.BeginTransactionAsync(ct);
        var ilanId = await _db.Satislar.Where(s => s.Id == id).Select(s => s.IlanId).FirstOrDefaultAsync(ct);
        var ilan = ilanId is { } no ? await KilitleAsync(no, ct) : null;
        // Kilit alındıktan sonra yeniden okunur: aynı kayıt bu arada başka bir ekrandan geri alınmış olabilir.
        var satis = await _db.Satislar.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new KayitBulunamadiHatasi("Satış kaydı", id);
        _db.Satislar.Remove(satis);
        await _db.SaveChangesAsync(ct);
        // İlan daha sonra yeniden kapatıldıysa (ör. ikinci kez kiralandıysa) eski kaydı silmek durumu değiştirmez.
        if (ilan is not null && Kapali(ilan.Durum) && !await _db.Satislar.AnyAsync(s => s.IlanId == ilan.Id && s.Id > id, ct))
            await _ilanlar.DurumDegistirAsync(ilan.Id, IlanDurumu.Aktif, ct);
        await islem.CommitAsync(ct);
    }

    public Task<List<Satis>> ListeleAsync(DateOnly? baslangic = null, DateOnly? bitis = null, CancellationToken ct = default)
    {
        var s = _db.Satislar.AsNoTracking();
        if (baslangic is { } b) s = s.Where(x => x.Tarih >= b);
        if (bitis is { } t) s = s.Where(x => x.Tarih <= t);
        return s.OrderByDescending(x => x.Tarih).ThenByDescending(x => x.Id).ToListAsync(ct);
    }

    /// <remarks>Toplamlar yalnızca gösterilen ayları kapsar.</remarks>
    public async Task<KazancOzetiDto> KazancAsync(int aySayisi = 12, CancellationToken ct = default)
    {
        aySayisi = Math.Clamp(aySayisi, 1, 60);
        var buAy = new DateOnly(Bugun.Year, Bugun.Month, 1);
        var ilk = buAy.AddMonths(1 - aySayisi);
        var kayitlar = await _db.Satislar.AsNoTracking().Where(s => s.Tarih >= ilk)
            .Select(s => new { s.Tarih, s.Tur, s.Komisyon }).ToListAsync(ct);
        var aylar = Enumerable.Range(0, aySayisi).Select(n => ilk.AddMonths(n)).Select(ay =>
        {
            var o = kayitlar.Where(k => k.Tarih.Year == ay.Year && k.Tarih.Month == ay.Month).ToList();
            return new AylikKazancDto(ay, o.Count(k => k.Tur == IlanTuru.Satilik), o.Count(k => k.Tur == IlanTuru.Kiralik), o.Sum(k => k.Komisyon));
        }).ToList();
        return new KazancOzetiDto(aylar[^1].Komisyon, aylar.Sum(a => a.Komisyon), aylar.Sum(a => a.SatisSayisi), aylar.Sum(a => a.KiralamaSayisi), aylar);
    }

    /// <summary>İlan satırını işlem bitene kadar kilitler; iki ekran aynı ilanı aynı anda kapatamaz.</summary>
    private async Task<Ilan?> KilitleAsync(int id, CancellationToken ct)
    {
        await _db.Database.ExecuteSqlAsync($"SELECT 1 FROM ilanlar WHERE id = {id} FOR UPDATE", ct);
        return await _db.Ilanlar.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
    }

    private static bool Kapali(IlanDurumu d) => d is IlanDurumu.Satildi or IlanDurumu.Kiralandi;
    private static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
