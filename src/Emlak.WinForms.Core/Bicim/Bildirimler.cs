using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Core.Bicim;

public enum BildirimTuru { Randevu, Talep, Ilan, Arama }

public enum HedefSayfa { BekleyenRandevular, OnayliRandevular, Ilanlar, Musteriler }

/// <summary>Bir bildirimin, özet kartının ya da liste satırının tıklanınca götürdüğü yer. KayitId boşsa yalnızca sayfa açılır.</summary>
public sealed record KayitHedefi(HedefSayfa Sayfa, int? KayitId = null);

/// <summary>
/// Zil menüsünde listelenen tek bir bildirim. <see cref="Anahtar"/> aynı olay için her yenilemede aynıdır (okundu takibi için).
/// <see cref="Sessiz"/> bildirim listede görünür ama okunmamış sayısına (rozete) katılmaz.
/// </summary>
public sealed record Bildirim(string Anahtar, BildirimTuru Tur, string Baslik, string Aciklama, KayitHedefi Hedef, bool Sessiz = false);

/// <summary>
/// Zil için bildirimleri üretir: bugünkü randevular, bekleyen talepler, günü gelen aramalar ve (tek satırda, rozete katılmadan) ilgi gören
/// ama randevusu olmayan ilanların özeti.
/// </summary>
public static class BildirimOlusturucu
{
    public static IReadOnlyList<Bildirim> Olustur(IEnumerable<RandevuSatiri> randevular, IEnumerable<IlanIlgiDto> ilgi, DateTime simdi,
        IEnumerable<GorusmeDto>? aramalar = null)
    {
        var liste = randevular.ToList();
        var sonuc = new List<Bildirim>();

        foreach (var r in liste
                     .Where(r => r.DurumDeger == RandevuDurumu.Onaylandi && r.Baslangic.Date == simdi.Date && r.Bitis > simdi)
                     .OrderBy(r => r.Baslangic))
        {
            sonuc.Add(new Bildirim($"randevu:{r.Id}:{r.Baslangic.Ticks}", BildirimTuru.Randevu,
                $"Bugün {r.Baslangic:HH:mm} - {r.TalepEden}",
                $"{r.IlanBaslik} · {KalanSure.Metin(r.Baslangic, simdi)}",
                new KayitHedefi(HedefSayfa.OnayliRandevular, r.Id)));
        }

        foreach (var r in liste.Where(r => r.DurumDeger == RandevuDurumu.Bekliyor && r.Bitis > simdi).OrderBy(r => r.Baslangic))
        {
            sonuc.Add(new Bildirim($"talep:{r.Id}", BildirimTuru.Talep,
                $"Bekleyen talep: {r.TalepEden}",
                $"{r.IlanBaslik} · {r.Baslangic:dd.MM.yyyy HH:mm}",
                new KayitHedefi(HedefSayfa.BekleyenRandevular, r.Id)));
        }

        var bugun = DateOnly.FromDateTime(simdi);
        foreach (var a in (aramalar ?? Enumerable.Empty<GorusmeDto>())
                     .Where(a => !a.HatirlatmaTamam && a.SonrakiArama <= bugun).OrderBy(a => a.SonrakiArama))
        {
            var neZaman = a.SonrakiArama == bugun ? "Bugün aranacak" : $"{a.SonrakiArama:dd.MM.yyyy} günü aranacaktı";
            sonuc.Add(new Bildirim($"arama:{a.Id}", BildirimTuru.Arama, $"Ara: {a.MusteriAdi}",
                string.Join(" · ", new[] { neZaman, a.MusteriTelefon, a.Not }.Where(x => !string.IsNullOrWhiteSpace(x))),
                new KayitHedefi(HedefSayfa.Musteriler, a.MusteriId)));
        }

        // Randevu sayılan talepler bekleyen ve onaylı olanlardır; reddedilen/iptal edilenler ilgi sayılmaz.
        var randevulu = liste.Where(r => r.DurumDeger is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi)
            .Select(r => r.IlanId).ToHashSet();
        var randevusuz = ilgi
            .Where(i => i.Goruntulenme >= IlanAnalizci.AzIlgiEsigi && !randevulu.Contains(i.IlanId))
            .OrderByDescending(i => i.Goruntulenme)
            .ToList();
        if (randevusuz.Count > 0)
        {
            var ilk = randevusuz[0];
            sonuc.Add(new Bildirim("ilan-ozeti", BildirimTuru.Ilan,
                $"{randevusuz.Count} ilan ilgi görüyor ama randevu almıyor",
                (randevusuz.Count > 1 ? "En çok bakılan: " : "") + $"{ilk.Baslik} ({ilk.Goruntulenme} görüntülenme)",
                // Tek ilan varsa doğrudan onun ayrıntısına, birden çoksa ilan listesine gidilir.
                new KayitHedefi(HedefSayfa.Ilanlar, randevusuz.Count == 1 ? ilk.IlanId : null),
                Sessiz: true));
        }

        return sonuc;
    }
}

/// <summary>Hangi bildirimlerin görüldüğünü tutar. Liste açılınca hepsi okundu olur; yeni bir bildirim gelince sayaç yeniden artar.</summary>
public sealed class BildirimTakibi
{
    private readonly HashSet<string> _okunan = new();

    public IReadOnlyList<Bildirim> Bildirimler { get; private set; } = Array.Empty<Bildirim>();

    public int OkunmamisSayisi => Bildirimler.Count(Okunmamis);

    public void Guncelle(IReadOnlyList<Bildirim> yeni)
    {
        Bildirimler = yeni;
        // Artık listede olmayanlar unutulur; sonradan geri gelirse yeniden okunmamış sayılır.
        _okunan.IntersectWith(yeni.Select(b => b.Anahtar));
    }

    public bool Okunmamis(Bildirim b) => !b.Sessiz && !_okunan.Contains(b.Anahtar);

    public void HepsiniOkunduYap()
    {
        foreach (var b in Bildirimler) _okunan.Add(b.Anahtar);
    }
}
