using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Emlak.Data.Services;

public class RandevuServisi : IRandevuServisi
{
    private readonly IRandevuRepository _randevular;
    private readonly IIlanRepository _ilanlar;
    private readonly IMusteriRepository _musteriler;
    private readonly EmlakDbContext _db;
    private readonly TimeProvider _zaman;

    public RandevuServisi(IRandevuRepository randevular, IIlanRepository ilanlar, IMusteriRepository musteriler, EmlakDbContext db, TimeProvider zaman)
    { _randevular = randevular; _ilanlar = ilanlar; _musteriler = musteriler; _db = db; _zaman = zaman; }

    public Task<List<Randevu>> ListeleAsync(RandevuDurumu? durum = null, DateOnly? tarih = null, CancellationToken ct = default)
    {
        DateTime? bas = null, bit = null;
        if (tarih is { } t) { bas = Zaman.UtcYap(t, TimeOnly.MinValue); bit = bas.Value.AddDays(1); }
        return _randevular.FiltreliListeleAsync(durum, bas, bit, ct);
    }

    public async Task<Randevu> TalepOlusturAsync(string ilanKodu, string ad, string telefon, DateTime baslangic, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(ad)) throw new DogrulamaHatasi("Ad gerekli.");
        if (string.IsNullOrWhiteSpace(telefon)) throw new DogrulamaHatasi("Telefon gerekli.");
        var ilan = await _ilanlar.KodlaGetirAsync(ilanKodu, ct);
        if (ilan is null || ilan.Durum == IlanDurumu.Pasif) throw new KayitBulunamadiHatasi("İlan");
        if (ilan.Durum != IlanDurumu.Aktif) throw new GecersizIslemHatasi("Bu ilan için artık randevu alınamıyor.");

        var simdi = _zaman.GetUtcNow().UtcDateTime;
        var bas = Zaman.UtcDuzelt(baslangic);
        var yerelTarih = Zaman.YerelTarih(bas);
        // Randevu ilanın sahibi olan emlakçıya gider; geçerli saatler onun çalışma saatlerinden hesaplanır.
        var saatler = await CalismaSaatleriAsync(ilan.EmlakciId, ct);
        var gecerli = SlotServisi.BosSlotlar(yerelTarih, saatler, Array.Empty<(DateTime, DateTime)>(), simdi);
        if (!gecerli.Contains(bas) || yerelTarih > Zaman.YerelTarih(simdi).AddDays(SlotServisi.MaksimumGunIleri))
            throw new DogrulamaHatasi("Seçilen saat geçerli bir randevu saati değil.");

        var r = new Randevu
        {
            EmlakciId = ilan.EmlakciId, IlanId = ilan.Id, TalepEdenAd = ad.Trim(), TalepEdenTelefon = telefon.Trim(),
            Baslangic = bas, Bitis = bas + SlotServisi.SlotSuresi, Durum = RandevuDurumu.Bekliyor
        };
        await KaydetAsync(r, "Seçtiğiniz saat az önce başka biri tarafından alındı. Lütfen başka bir saat seçin.", ct);
        return r;
    }

    public async Task<Randevu> ElleEkleAsync(RandevuEkleDto dto, CancellationToken ct = default)
    {
        Dogrulayici.Dogrula(dto);
        var ilan = await _ilanlar.GetirAsync(dto.IlanId, ct) ?? throw new DogrulamaHatasi("İlan bulunamadı.");
        if (_db.AktifEmlakciId is { } ben && ilan.EmlakciId != ben)
            throw new YetkiHatasi("Bu ilan başka bir emlakçıya ait; randevu için ilan sahibiyle iletişime geçin.");
        if (dto.MusteriId is { } mid && !await _musteriler.VarMiAsync(m => m.Id == mid, ct)) throw new DogrulamaHatasi("Müşteri bulunamadı.");
        var bas = Zaman.UtcDuzelt(dto.Baslangic);
        var bit = Zaman.UtcDuzelt(dto.Bitis ?? bas + SlotServisi.SlotSuresi);
        if (bit <= bas) throw new DogrulamaHatasi("Bitiş, başlangıçtan sonra olmalı.");
        if (bit <= _zaman.GetUtcNow().UtcDateTime) throw new DogrulamaHatasi("Geçmiş bir saate randevu eklenemez.");
        if (IlanServisi.KapandiMi(ilan.Durum)) throw new DogrulamaHatasi("Satılmış veya kiralanmış ilana randevu eklenemez.");
        const string cakisma = "Bu saat aralığında başka bir randevu var.";
        if (await _randevular.CakisanVarMiAsync(ilan.EmlakciId, bas, bit, null, ct)) throw new CakismaHatasi(cakisma);

        var r = new Randevu
        {
            EmlakciId = ilan.EmlakciId, IlanId = dto.IlanId, MusteriId = dto.MusteriId, TalepEdenAd = dto.TalepEdenAd.Trim(), TalepEdenTelefon = dto.TalepEdenTelefon.Trim(),
            Baslangic = bas, Bitis = bit, Durum = RandevuDurumu.Onaylandi, Not = dto.Not
        };
        await KaydetAsync(r, cakisma, ct);
        return r;
    }

    public Task<Randevu> OnaylaAsync(int id, CancellationToken ct = default) => DurumDegistirAsync(id, RandevuDurumu.Onaylandi, ct, RandevuDurumu.Bekliyor);
    public Task<Randevu> ReddetAsync(int id, CancellationToken ct = default) => DurumDegistirAsync(id, RandevuDurumu.Reddedildi, ct, RandevuDurumu.Bekliyor);
    public Task<Randevu> IptalAsync(int id, CancellationToken ct = default) => DurumDegistirAsync(id, RandevuDurumu.Iptal, ct, RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi);

    private async Task<Randevu> DurumDegistirAsync(int id, RandevuDurumu yeni, CancellationToken ct, params RandevuDurumu[] izinliOnceki)
    {
        var r = await _randevular.DetayliGetirAsync(id, ct) ?? throw new KayitBulunamadiHatasi("Randevu", id);
        if (!izinliOnceki.Contains(r.Durum)) throw new GecersizIslemHatasi("Randevunun mevcut durumu bu işleme izin vermiyor.");
        if (yeni == RandevuDurumu.Onaylandi)
        {
            if (r.Bitis <= _zaman.GetUtcNow().UtcDateTime) throw new GecersizIslemHatasi("Bu talebin süresi geçmiş; onaylanamaz.");
            if (r.Ilan is { } ilan && IlanServisi.KapandiMi(ilan.Durum)) throw new GecersizIslemHatasi("Bu ilan satılmış veya kiralanmış; randevusu onaylanamaz.");
        }
        r.Durum = yeni;
        await _randevular.GuncelleAsync(r, ct);
        return r;
    }

    public async Task<MusteriyeCevirmeSonucu> MusteriyeCevirAsync(int randevuId, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var emlakciId = await _db.Randevular.Where(x => x.Id == randevuId).Select(x => x.EmlakciId).FirstOrDefaultAsync(ct);
        // Aynı anda iki kez basılırsa iki müşteri açılmasın: emlakçının çevirme işlemleri sıraya girer.
        await _db.Database.ExecuteSqlAsync($"SELECT 1 FROM kullanicilar WHERE id = {emlakciId} FOR UPDATE", ct);
        var r = await _randevular.DetayliGetirAsync(randevuId, ct) ?? throw new KayitBulunamadiHatasi("Randevu", randevuId);
        await _db.Entry(r).ReloadAsync(ct);
        if (r.MusteriId is { } mevcutId && await _db.Musteriler.FirstOrDefaultAsync(m => m.Id == mevcutId, ct) is { } bagli)
            return new MusteriyeCevirmeSonucu(bagli, false);

        var anahtar = TelefonNumarasi.Anahtar(r.TalepEdenTelefon);
        var ad = r.TalepEdenAd.Trim();
        // Telefon yazımları farklı olabildiği için karşılaştırma bellekte yapılır. Aynı numarada birden çok kayıt varsa adı tutan önce gelir.
        var musteri = anahtar is null ? null
            : (await _db.Musteriler.Where(m => m.EmlakciId == r.EmlakciId && m.Telefon != null).OrderBy(m => m.Id).ToListAsync(ct))
                .Where(m => TelefonNumarasi.Anahtar(m.Telefon) == anahtar)
                .OrderByDescending(m => string.Equals(m.AdSoyad, ad, StringComparison.CurrentCultureIgnoreCase)).FirstOrDefault();
        var yeni = musteri is null;
        if (musteri is null)
        {
            musteri = new Musteri
            {
                EmlakciId = r.EmlakciId, AdSoyad = ad, Telefon = r.TalepEdenTelefon.Trim(),
                ArananTur = r.Ilan?.Tur, ArananTip = r.Ilan?.Tip, ArananIl = r.Ilan?.Il, ArananIlce = r.Ilan?.Ilce
            };
            _db.Musteriler.Add(musteri);
            await _db.SaveChangesAsync(ct);
        }

        r.MusteriId = musteri.Id;
        if (anahtar is not null)
            foreach (var diger in await _db.Randevular.Where(x => x.EmlakciId == r.EmlakciId && x.MusteriId == null && x.Id != r.Id).ToListAsync(ct))
                if (TelefonNumarasi.Anahtar(diger.TalepEdenTelefon) == anahtar) diger.MusteriId = musteri.Id;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new MusteriyeCevirmeSonucu(musteri, yeni);
    }

    /// <summary>Oturum açmış emlakçının o günkü boş slotları.</summary>
    public Task<List<DateTime>> BosSlotlarAsync(DateOnly tarih, CancellationToken ct = default) =>
        EmlakciBosSlotlariAsync(_db.AktifEmlakciId, tarih, ct);

    /// <summary>Belirli bir emlakçının (ör. ilan sahibinin) o günkü boş slotları.</summary>
    public async Task<List<DateTime>> EmlakciBosSlotlariAsync(int? emlakciId, DateOnly tarih, CancellationToken ct = default)
    {
        var saatler = await CalismaSaatleriAsync(emlakciId, ct);
        var bas = Zaman.UtcYap(tarih, TimeOnly.MinValue);
        var mesgul = await _randevular.MesgulAraliklarAsync(emlakciId, bas, bas.AddDays(1), ct);
        return SlotServisi.BosSlotlar(tarih, saatler, mesgul, _zaman.GetUtcNow().UtcDateTime);
    }

    private Task<List<MusaitSaat>> CalismaSaatleriAsync(int? emlakciId, CancellationToken ct) =>
        _db.MusaitSaatler.AsNoTracking().IgnoreQueryFilters().Where(s => s.EmlakciId == emlakciId).ToListAsync(ct);

    public Task<List<MusaitSaat>> MusaitSaatleriGetirAsync(CancellationToken ct = default) =>
        _db.MusaitSaatler.AsNoTracking().OrderBy(s => s.GunHaftasi).ThenBy(s => s.Baslangic).ToListAsync(ct);

    public async Task MusaitSaatleriKaydetAsync(IEnumerable<MusaitSaatDto> saatler, CancellationToken ct = default)
    {
        var liste = saatler.ToList();
        if (liste.Any(s => s.GunHaftasi is < 0 or > 6 || s.Bitis <= s.Baslangic))
            throw new DogrulamaHatasi("Gün 0-6 arasında olmalı ve bitiş saati başlangıçtan sonra olmalı.");
        foreach (var gun in liste.GroupBy(s => s.GunHaftasi))
        {
            var sirali = gun.OrderBy(s => s.Baslangic).ToList();
            for (int i = 1; i < sirali.Count; i++)
                if (sirali[i].Baslangic < sirali[i - 1].Bitis) throw new DogrulamaHatasi("Aynı gün içindeki çalışma aralıkları çakışamaz.");
        }
        if (_db.AktifEmlakciId is not { } ben) throw new YetkiHatasi("Çalışma saatlerini kaydetmek için oturum açın.");
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        _db.MusaitSaatler.RemoveRange(_db.MusaitSaatler);
        _db.MusaitSaatler.AddRange(liste.Select(s => new MusaitSaat { EmlakciId = ben, GunHaftasi = s.GunHaftasi, Baslangic = s.Baslangic, Bitis = s.Bitis }));
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>Kaydeder; veritabanındaki exclusion constraint (23P01) ihlalini CakismaHatasi'na çevirir (yarış durumuna karşı son savunma).</summary>
    private async Task KaydetAsync(Randevu r, string cakismaMesaji, CancellationToken ct)
    {
        try { await _randevular.EkleAsync(r, ct); }
        catch (DbUpdateException e) when (CakismaMi(e))
        {
            _db.Entry(r).State = EntityState.Detached;
            throw new CakismaHatasi(cakismaMesaji, e);
        }
    }

    public static bool CakismaMi(Exception e)
    {
        for (var x = e; x is not null; x = x.InnerException!)
            if (x is PostgresException { SqlState: "23P01" }) return true;
        return false;
    }
}
