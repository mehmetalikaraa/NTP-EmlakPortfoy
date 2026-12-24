using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Data.YapayZeka;

/// <summary>Yanıttaki [M12] / [R5] kodunun karşılığı. Yalnızca bu bilgisayarda kalır, yapay zekaya gönderilmez.</summary>
public sealed record SohbetKisisi(string Ad, string? Telefon);

/// <summary>
/// Sohbet asistanına verilen veri özeti. <paramref name="Metin"/> yapay zekaya gider ve telefon/e-posta içermez;
/// kişiler kısa kodla anılır, telefon <see cref="YanitiCoz"/> ile yerelde eklenir.
/// </summary>
public sealed partial record SohbetVerisi(string Metin, IReadOnlyDictionary<string, SohbetKisisi> Kisiler)
{
    /// <summary>"Ali Veli [M12]" -> "Ali Veli (0532 ...)"; ad yazılmamışsa ad da eklenir, bilinmeyen kod silinir.</summary>
    public string YanitiCoz(string yanit)
    {
        var sb = new StringBuilder();
        var son = 0;
        foreach (Match e in Kod().Matches(yanit))
        {
            sb.Append(yanit, son, e.Index - son);
            son = e.Index + e.Length;
            var parcalar = new List<string>();
            foreach (var kod in e.Groups["kod"].Captures.Select(c => c.Value.ToUpperInvariant()))
            {
                if (!Kisiler.TryGetValue(kod, out var kisi)) continue;
                var telefon = string.IsNullOrWhiteSpace(kisi.Telefon) ? "telefonu kayıtlı değil" : kisi.Telefon.Trim();
                var adYazili = parcalar.Count == 0 && EslestirmeServisi.Normalize(sb.ToString()).EndsWith(EslestirmeServisi.Normalize(kisi.Ad), StringComparison.Ordinal);
                parcalar.Add(adYazili ? $"({telefon})" : $"{kisi.Ad} ({telefon})");
            }
            if (parcalar.Count > 0) sb.Append(string.Join(", ", parcalar));
            else while (sb.Length > 0 && sb[^1] == ' ') sb.Length--;
        }
        return sb.Append(yanit, son, yanit.Length - son).ToString();
    }

    [GeneratedRegex(@"\[\s*(?<kod>[MR]\d+)(?:\s*,\s*(?<kod>[MR]\d+))*\s*\]", RegexOptions.IgnoreCase)]
    private static partial Regex Kod();
}

/// <summary>
/// Oturum açmış emlakçının kendi kayıtlarından kısa ve boyutu sınırlı bir Türkçe özet çıkarır.
/// Tablolar <see cref="EmlakDbContext"/> filtreleriyle emlakçıya özeldir; ilanlar herkese açık olduğu için burada ayrıca süzülür.
/// </summary>
public sealed class SohbetVerisiToplayici
{
    /// <summary>Özet metninin üst sınırı (karakter). Bölümlerin kendi payları vardır; uzun bir liste diğerlerini dışarıda bırakmaz.</summary>
    public const int MaksUzunluk = 16_000;
    /// <summary>"En uygun eşleşmeler" bölümüne girmek için gereken uyum (%).</summary>
    public const int EslesmeEsigi = 70;

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private readonly EmlakDbContext _db;
    private readonly EslestirmeServisi _eslestirme;
    private readonly TimeProvider _zaman;

    public SohbetVerisiToplayici(EmlakDbContext db, EslestirmeServisi? eslestirme = null, TimeProvider? zaman = null)
    {
        _db = db;
        _eslestirme = eslestirme ?? new EslestirmeServisi();
        _zaman = zaman ?? TimeProvider.System;
    }

    public async Task<SohbetVerisi> ToplaAsync(CancellationToken ct = default)
    {
        // Emlakçı belli değilse sorgu filtreleri uygulanmaz ve herkesin kaydı okunurdu.
        var ben = _db.AktifEmlakciId ?? throw new YetkiHatasi("Sohbet asistanı için önce oturum açın.");
        var simdi = _zaman.GetUtcNow().UtcDateTime;
        var bugun = Zaman.YerelTarih(simdi);
        var gunBas = Zaman.UtcYap(bugun, TimeOnly.MinValue);

        var musteriler = await _db.Musteriler.AsNoTracking().OrderBy(m => m.Id).ToListAsync(ct);
        var ilanlar = await _db.Ilanlar.AsNoTracking().Where(i => i.EmlakciId == ben).OrderByDescending(i => i.OlusturmaTarihi).ToListAsync(ct);
        var randevular = await _db.Randevular.AsNoTracking().Include(r => r.Ilan)
            .Where(r => r.Durum == RandevuDurumu.Bekliyor || (r.Durum == RandevuDurumu.Onaylandi && r.Baslangic >= gunBas))
            .OrderBy(r => r.Baslangic).ToListAsync(ct);
        var randevuSayilari = await _db.Randevular.AsNoTracking()
            .Where(r => r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi)
            .GroupBy(r => r.IlanId).Select(g => new { g.Key, Sayi = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Sayi, ct);
        var sonGorusmeler = await _db.Gorusmeler.AsNoTracking().GroupBy(g => g.MusteriId)
            .Select(g => new { g.Key, Tarih = g.Max(x => x.Tarih) }).ToDictionaryAsync(x => x.Key, x => x.Tarih, ct);
        var hatirlatmalar = await _db.Gorusmeler.AsNoTracking().Where(g => !g.HatirlatmaTamam && g.SonrakiArama != null)
            .OrderBy(g => g.SonrakiArama).ThenBy(g => g.Id).ToListAsync(ct);
        var ayBasi = new DateOnly(bugun.Year, bugun.Month, 1);
        var ayBitis = ayBasi.AddMonths(1);
        var satislar = await _db.Satislar.AsNoTracking().Where(s => s.Tarih >= ayBasi && s.Tarih < ayBitis)
            .OrderByDescending(s => s.Tarih).ThenByDescending(s => s.Id).ToListAsync(ct);

        var kisiler = musteriler.ToDictionary(m => "M" + m.Id, m => new SohbetKisisi(m.AdSoyad, m.Telefon));
        string Musteri(int id) => kisiler.TryGetValue("M" + id, out var k) ? $"{Temiz(k.Ad, 60)} [M{id}]" : "(silinmiş müşteri)";
        string TalepEden(Randevu r)
        {
            if (r.MusteriId is { } m && kisiler.ContainsKey("M" + m)) return Musteri(m);
            kisiler["R" + r.Id] = new SohbetKisisi(r.TalepEdenAd, r.TalepEdenTelefon);
            return $"{Temiz(r.TalepEdenAd, 60)} [R{r.Id}] (müşteri kaydı yok)";
        }
        string RandevuSatiri(Randevu r) =>
            $"{Zaman.YerelDen(r.Baslangic).ToString("d MMMM dddd HH:mm", Tr)}: {TalepEden(r)}, ilan \"{Temiz(r.Ilan?.Baslik, 80)}\"" + Not(r.Not);

        var aktifIlanlar = ilanlar.Where(i => i.Durum == IlanDurumu.Aktif).ToList();
        var onayli = randevular.Where(r => r.Durum == RandevuDurumu.Onaylandi && r.Bitis > simdi).ToList();
        var bugunku = onayli.Where(r => Zaman.YerelTarih(r.Baslangic) == bugun).ToList();
        var gelecek = onayli.Where(r => Zaman.YerelTarih(r.Baslangic) > bugun).ToList();
        var bekleyen = randevular.Where(r => r.Durum == RandevuDurumu.Bekliyor).OrderBy(r => r.Baslangic < simdi).ThenBy(r => r.Baslangic).ToList();
        var gunuGelen = hatirlatmalar.Where(g => g.SonrakiArama <= bugun).ToList();
        var ileriArama = hatirlatmalar.Where(g => g.SonrakiArama > bugun).GroupBy(g => g.MusteriId).ToDictionary(g => g.Key, g => g.First().SonrakiArama!.Value);

        var sb = new StringBuilder();
        sb.AppendLine($"Bugün: {bugun.ToString("d MMMM yyyy dddd", Tr)}, saat {Zaman.YerelDen(simdi):HH:mm}");
        sb.AppendLine($"Toplamlar: {musteriler.Count} müşteri, {aktifIlanlar.Count} aktif ilan, {ilanlar.Count(i => i.Durum is IlanDurumu.Satildi or IlanDurumu.Kiralandi)} satılmış/kiralanmış ilan, {ilanlar.Count(i => i.Durum == IlanDurumu.Pasif)} pasif ilan");

        Bolum(sb, "Günü gelen veya geçmiş aramalar", gunuGelen, 1800, g =>
            $"{Musteri(g.MusteriId)}: planlanan gün {Gun(g.SonrakiArama!.Value)}{(g.SonrakiArama < bugun ? $" ({bugun.DayNumber - g.SonrakiArama.Value.DayNumber} gün gecikti)" : " (bugün)")}" + Not(g.Not));
        Bolum(sb, "Bugünkü onaylı randevular", bugunku, 1500, RandevuSatiri);
        Bolum(sb, "Onay bekleyen randevu talepleri", bekleyen, 1800, r => RandevuSatiri(r) + (r.Baslangic < simdi ? " (saati geçmiş)" : ""));
        Bolum(sb, "Sonraki günlerin onaylı randevuları", gelecek, 1500, RandevuSatiri);

        var eslesmeler = musteriler.Where(KriteriVar)
            .SelectMany(m => aktifIlanlar.Select(i => (Musteri: m, Ilan: i, Uyum: _eslestirme.Puanla(m, i)))
                .Where(x => x.Uyum >= EslesmeEsigi).OrderByDescending(x => x.Uyum).Take(2))
            .OrderByDescending(x => x.Uyum).ThenBy(x => x.Musteri.Id).ToList();
        Bolum(sb, "En uygun müşteri-ilan eşleşmeleri", eslesmeler, 2200, x =>
            $"{Musteri(x.Musteri.Id)} - \"{Temiz(x.Ilan.Baslik, 80)}\": uyum %{x.Uyum}, {Temiz(EslesmeAciklayici.Acikla(x.Musteri, x.Ilan).Ozet, 160)}");

        // En uzun süredir görüşülmeyenler önce: liste kısalırsa "kimi aramalıyım" için önemli olanlar kalır.
        var sirali = musteriler.OrderBy(m => sonGorusmeler.TryGetValue(m.Id, out var t) ? t : DateTime.MinValue).ThenBy(m => m.OlusturmaTarihi).ToList();
        Bolum(sb, "Müşteriler (en uzun süredir görüşülmeyen önce)", sirali, 3000, m =>
            $"{Musteri(m.Id)}: {Kriter(m)}; son görüşme {(sonGorusmeler.TryGetValue(m.Id, out var t) ? Gun(Zaman.YerelTarih(t)) : "kayıtlı değil")}"
            + (ileriArama.TryGetValue(m.Id, out var ileri) ? $"; sonraki arama {Gun(ileri)}" : "") + Not(m.Not));

        Bolum(sb, "Aktif ilanlar", aktifIlanlar.OrderByDescending(i => i.GoruntulenmeSayisi).ToList(), 2800, i =>
            $"\"{Temiz(i.Baslik, 80)}\": {(i.Tur == IlanTuru.Satilik ? "satılık" : "kiralık")}, {Para(i.Fiyat)}, {Temiz(i.Ilce, 40)}/{Temiz(i.Il, 40)}"
            + (string.IsNullOrWhiteSpace(i.OdaSayisi) ? "" : $", {i.OdaSayisi}") + (i.M2 is { } m2 ? $", {m2} m²" : "")
            + $", {i.GoruntulenmeSayisi} görüntülenme, "
            + (randevuSayilari.TryGetValue(i.Id, out var n) ? $"{n} randevu" : "hiç randevu yok")
            + $", {Math.Max(0, bugun.DayNumber - Zaman.YerelTarih(i.OlusturmaTarihi).DayNumber)} gündür yayında");

        Bolum(sb, $"Bu ay kapatılan satış ve kiralamalar (toplam komisyon {Para(satislar.Sum(s => s.Komisyon))})", satislar, 1000, s =>
            $"{Gun(s.Tarih)}: \"{Temiz(s.IlanBaslik, 80)}\" {(s.Tur == IlanTuru.Satilik ? "satıldı" : "kiralandı")}, {Para(s.SonFiyat)}, komisyon {Para(s.Komisyon)}");

        return new SohbetVerisi(sb.ToString().TrimEnd(), kisiler);
    }

    /// <summary>Bölümü karakter payı dolana kadar yazar; sığmayan kayıtların sayısı belirtilir ki yanıt eksik listeyi tam sanmasın.</summary>
    private static void Bolum<T>(StringBuilder sb, string baslik, IReadOnlyList<T> kayitlar, int pay, Func<T, string> satir)
    {
        sb.AppendLine().AppendLine($"## {baslik}: {(kayitlar.Count == 0 ? "yok" : kayitlar.Count + " kayıt")}");
        var kullanilan = 0;
        for (int n = 0; n < kayitlar.Count; n++)
        {
            var s = "- " + satir(kayitlar[n]);
            if (kullanilan + s.Length > pay)
            {
                sb.AppendLine($"- (yer kalmadığı için {kayitlar.Count - n} kayıt daha gösterilmedi)");
                return;
            }
            sb.AppendLine(s);
            kullanilan += s.Length;
        }
    }

    private static bool KriteriVar(Musteri m) => m.ArananTur is not null || m.ArananTip is not null || m.MinFiyat is not null || m.MaxFiyat is not null
        || !string.IsNullOrWhiteSpace(m.ArananIl) || !string.IsNullOrWhiteSpace(m.ArananIlce)
        || m.MinOda is not null || m.MaxOda is not null || m.MinM2 is not null || m.MaxM2 is not null;

    private static string Kriter(Musteri m)
    {
        if (!KriteriVar(m)) return "arama kriteri girilmemiş";
        var p = new List<string>();
        if (m.ArananTur is { } t) p.Add(t == IlanTuru.Satilik ? "satılık" : "kiralık");
        if (m.ArananTip is { } tip) p.Add(tip switch { IlanTipi.Daire => "daire", IlanTipi.Villa => "villa", IlanTipi.Arsa => "arsa", _ => "işyeri" });
        var yer = Temiz($"{m.ArananIlce} {m.ArananIl}", 60);
        if (yer.Length > 0) p.Add(yer);
        if (m.MinFiyat is not null || m.MaxFiyat is not null) p.Add($"bütçe {(m.MinFiyat is { } a ? Para(a) : "-")} ile {(m.MaxFiyat is { } b ? Para(b) : "-")} arası");
        if (m.MinOda is not null || m.MaxOda is not null) p.Add($"salon dahil oda {m.MinOda?.ToString() ?? "-"}..{m.MaxOda?.ToString() ?? "-"}");
        if (m.MinM2 is not null || m.MaxM2 is not null) p.Add($"m² {m.MinM2?.ToString() ?? "-"}..{m.MaxM2?.ToString() ?? "-"}");
        return string.Join(", ", p);
    }

    private static string Not(string? s) => Temiz(s, 120) is { Length: > 0 } t ? $"; not: {t}" : "";
    private static string Gun(DateOnly d) => d.ToString("d MMMM yyyy", Tr);
    private static string Para(decimal d) => d.ToString("N0", Tr) + " TL";

    /// <summary>
    /// Serbest metni tek satıra indirir, telefon/e-postayı gizler ve özetin yapısını (kod, etiket, bölüm) taklit edebilecek işaretleri çıkarır.
    /// </summary>
    private static string Temiz(string? s, int maks)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var t = KisiselVeriMaskesi.Gizle(s); // kısaltmadan önce: yarım kalan numara tanınmaz
        t = string.Concat(t.Select(c => c is '[' or ']' or '<' or '>' or '"' or '#' || char.IsControl(c) ? ' ' : c));
        t = string.Join(' ', t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return t.Length > maks ? t[..maks].TrimEnd() + "…" : t;
    }
}
