using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.Services;

public enum VitrinSiralama { Yeni, FiyatArtan, FiyatAzalan }

/// <summary>Herkese açık vitrin araması. Durum her zaman "aktif"tir; filtrede bulunmaz.</summary>
public record VitrinFiltre
{
    public string? Il { get; init; }
    public string? Ilce { get; init; }
    public IlanTuru? Tur { get; init; }
    public IlanTipi? Tip { get; init; }
    public decimal? MinFiyat { get; init; }
    public decimal? MaxFiyat { get; init; }
    /// <summary>İlandaki oda sayısı metni, örn. "3+1".</summary>
    public string? Oda { get; init; }
    public int? MinM2 { get; init; }
    public int? MaxM2 { get; init; }
    public string? Metin { get; init; }
    public VitrinSiralama Siralama { get; init; } = VitrinSiralama.Yeni;
}

/// <summary>Liste satırı için gereken asgari, müşteriye açık alanlar (ev sahibi bilgisi YOK).</summary>
public record VitrinIlanOzeti(
    int Id, string Kod, string Baslik, IlanTuru Tur, IlanTipi Tip, decimal Fiyat, string Il, string Ilce, string? Mahalle,
    string? OdaSayisi, int? M2, DateTime OlusturmaTarihi, string? KapakYolu, int FotoSayisi, string? DanismanAdi = null)
{
    /// <summary>Son 30 günde fiyat düştüyse eski fiyat ve yüzde; yoksa null.</summary>
    public FiyatDususu? Dusus { get; init; }
}

public record VitrinSecenekleri(List<string> Iller, List<(string Il, string Ilce)> Ilceler, List<string> Odalar);

public interface IVitrinServisi
{
    Task<SayfaliSonuc<VitrinIlanOzeti>> AraAsync(VitrinFiltre filtre, int sayfa, int sayfaBoyutu = 20, CancellationToken ct = default);
    Task<VitrinSecenekleri> SeceneklerAsync(CancellationToken ct = default);
    /// <summary>Verilen herkese açık kodlardan yalnızca aktif olanları döndürür (favorilerim görünümü).</summary>
    Task<List<VitrinIlanOzeti>> KodlarlaGetirAsync(IReadOnlyCollection<string> kodlar, CancellationToken ct = default);
}

public class VitrinServisi : IVitrinServisi
{
    private readonly EmlakDbContext _db;
    private readonly TimeProvider _zaman;
    public VitrinServisi(EmlakDbContext db, TimeProvider? zaman = null) { _db = db; _zaman = zaman ?? TimeProvider.System; }

    private static string KacisLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private IQueryable<Ilan> Aktifler() => _db.Ilanlar.AsNoTracking().Where(i => i.Durum == IlanDurumu.Aktif);

    private async Task<List<VitrinIlanOzeti>> OzetAsync(IQueryable<Ilan> q, CancellationToken ct)
    {
        var liste = await Ozet(q).ToListAsync(ct);
        var simdi = _zaman.GetUtcNow().UtcDateTime;
        return liste.Select(x => x.Ilan with { Dusus = FiyatKurallari.Dusus(x.Ilan.Fiyat, x.Degisimler, simdi) }).ToList();
    }

    private sealed record OzetSatiri(VitrinIlanOzeti Ilan, List<FiyatDegisimi> Degisimler);

    private IQueryable<OzetSatiri> Ozet(IQueryable<Ilan> q) => q.Select(i => new OzetSatiri(new VitrinIlanOzeti(
        i.Id, i.HerkeseAcikKod, i.Baslik, i.Tur, i.Tip, i.Fiyat, i.Il, i.Ilce, i.Mahalle, i.OdaSayisi, i.M2, i.OlusturmaTarihi,
        // Kapak fotoğrafı, sayısı ve fiyat geçmişi aynı sorguda (alt sorgu) gelir; satır başına ek sorgu yok.
        i.Fotograflar.OrderBy(f => f.Sira).ThenBy(f => f.Id).Select(f => f.DosyaYolu).FirstOrDefault(),
        i.Fotograflar.Count(),
        i.Emlakci != null ? i.Emlakci.AdSoyad : null),
        _db.FiyatGecmisi.Where(f => f.IlanId == i.Id).ToList()));

    public async Task<SayfaliSonuc<VitrinIlanOzeti>> AraAsync(VitrinFiltre f, int sayfa, int sayfaBoyutu = 20, CancellationToken ct = default)
    {
        sayfaBoyutu = Math.Clamp(sayfaBoyutu, 1, 100);
        var q = Aktifler();
        if (!string.IsNullOrWhiteSpace(f.Il)) { var il = KacisLike(f.Il.Trim()); q = q.Where(i => EF.Functions.ILike(i.Il, il)); }
        if (!string.IsNullOrWhiteSpace(f.Ilce)) { var ilce = KacisLike(f.Ilce.Trim()); q = q.Where(i => EF.Functions.ILike(i.Ilce, ilce)); }
        if (f.Tur is { } t) q = q.Where(i => i.Tur == t);
        if (f.Tip is { } tp) q = q.Where(i => i.Tip == tp);
        if (f.MinFiyat is { } mn) q = q.Where(i => i.Fiyat >= mn);
        if (f.MaxFiyat is { } mx) q = q.Where(i => i.Fiyat <= mx);
        if (!string.IsNullOrWhiteSpace(f.Oda)) { var oda = f.Oda.Trim(); q = q.Where(i => i.OdaSayisi == oda); }
        if (f.MinM2 is { } m1) q = q.Where(i => i.M2 >= m1);
        if (f.MaxM2 is { } m2) q = q.Where(i => i.M2 <= m2);
        if (!string.IsNullOrWhiteSpace(f.Metin))
        {
            var kalip = "%" + KacisLike(f.Metin.Trim()) + "%";
            q = q.Where(i => EF.Functions.ILike(i.Baslik, kalip) || EF.Functions.ILike(i.Mahalle ?? "", kalip)
                || EF.Functions.ILike(i.Ilce, kalip) || EF.Functions.ILike(i.Il, kalip) || EF.Functions.ILike(i.Aciklama ?? "", kalip));
        }
        var toplam = await q.CountAsync(ct);
        var sirali = f.Siralama switch
        {
            VitrinSiralama.FiyatArtan => q.OrderBy(i => i.Fiyat).ThenByDescending(i => i.Id),
            VitrinSiralama.FiyatAzalan => q.OrderByDescending(i => i.Fiyat).ThenByDescending(i => i.Id),
            _ => q.OrderByDescending(i => i.OlusturmaTarihi).ThenByDescending(i => i.Id)
        };
        var sonSayfa = Math.Max(1, (int)Math.Ceiling(toplam / (double)sayfaBoyutu));
        sayfa = Math.Clamp(sayfa, 1, sonSayfa);
        var ogeler = await OzetAsync(sirali.Skip((sayfa - 1) * sayfaBoyutu).Take(sayfaBoyutu), ct);
        return new SayfaliSonuc<VitrinIlanOzeti>(ogeler, toplam, sayfa, sayfaBoyutu);
    }

    public async Task<VitrinSecenekleri> SeceneklerAsync(CancellationToken ct = default)
    {
        var ciftler = await Aktifler().Select(i => new { i.Il, i.Ilce }).Distinct().ToListAsync(ct);
        var odalar = await Aktifler().Where(i => i.OdaSayisi != null).Select(i => new { i.OdaSayisi, i.Oda }).Distinct().ToListAsync(ct);
        var tr = new System.Globalization.CultureInfo("tr-TR");
        return new VitrinSecenekleri(
            ciftler.Select(c => c.Il).Distinct().OrderBy(x => x, StringComparer.Create(tr, true)).ToList(),
            ciftler.OrderBy(c => c.Il, StringComparer.Create(tr, true)).ThenBy(c => c.Ilce, StringComparer.Create(tr, true)).Select(c => (c.Il, c.Ilce)).ToList(),
            odalar.OrderBy(o => o.Oda ?? int.MaxValue).ThenBy(o => o.OdaSayisi, StringComparer.Ordinal).Select(o => o.OdaSayisi!).Distinct().ToList());
    }

    public Task<List<VitrinIlanOzeti>> KodlarlaGetirAsync(IReadOnlyCollection<string> kodlar, CancellationToken ct = default)
    {
        var liste = kodlar.Take(100).ToList();
        return OzetAsync(Aktifler().Where(i => liste.Contains(i.HerkeseAcikKod)).OrderByDescending(i => i.OlusturmaTarihi), ct);
    }
}
