using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Core.Bicim;

public enum BildirimTuru { Randevu, Talep, Ilan, Arama }

/// <summary>Zil menüsünde listelenen tek bir bildirim. <see cref="Anahtar"/> aynı olay için her yenilemede aynıdır (okundu takibi için).</summary>
public sealed record Bildirim(string Anahtar, BildirimTuru Tur, string Baslik, string Aciklama);

/// <summary>Zil için bildirimleri üretir: bugünkü randevular, bekleyen talepler, günü gelen aramalar ve ilgi gören ama randevusu olmayan ilanlar.</summary>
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
                $"{r.IlanBaslik} · {KalanSure.Metin(r.Baslangic, simdi)}"));
        }

        foreach (var r in liste.Where(r => r.DurumDeger == RandevuDurumu.Bekliyor && r.Bitis > simdi).OrderBy(r => r.Baslangic))
        {
            sonuc.Add(new Bildirim($"talep:{r.Id}", BildirimTuru.Talep,
                $"Bekleyen talep: {r.TalepEden}",
                $"{r.IlanBaslik} · {r.Baslangic:dd.MM.yyyy HH:mm}"));
        }

        var bugun = DateOnly.FromDateTime(simdi);
        foreach (var a in (aramalar ?? Enumerable.Empty<GorusmeDto>())
                     .Where(a => !a.HatirlatmaTamam && a.SonrakiArama <= bugun).OrderBy(a => a.SonrakiArama))
        {
            var neZaman = a.SonrakiArama == bugun ? "Bugün aranacak" : $"{a.SonrakiArama:dd.MM.yyyy} günü aranacaktı";
            sonuc.Add(new Bildirim($"arama:{a.Id}", BildirimTuru.Arama, $"Ara: {a.MusteriAdi}",
                string.Join(" · ", new[] { neZaman, a.MusteriTelefon, a.Not }.Where(x => !string.IsNullOrWhiteSpace(x)))));
        }

        // Randevu sayılan talepler bekleyen ve onaylı olanlardır; reddedilen/iptal edilenler ilgi sayılmaz.
        var randevulu = liste.Where(r => r.DurumDeger is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi)
            .Select(r => r.IlanId).ToHashSet();
        foreach (var i in ilgi
                     .Where(i => i.Goruntulenme >= IlanAnalizci.AzIlgiEsigi && !randevulu.Contains(i.IlanId))
                     .OrderByDescending(i => i.Goruntulenme))
        {
            sonuc.Add(new Bildirim($"ilan:{i.IlanId}", BildirimTuru.Ilan,
                $"İlan randevu almıyor: {i.Baslik}",
                $"{i.Goruntulenme} görüntülenme, {i.Favori} favori; henüz randevu yok."));
        }

        return sonuc;
    }
}

/// <summary>Hangi bildirimlerin görüldüğünü tutar. Liste açılınca hepsi okundu olur; yeni bir bildirim gelince sayaç yeniden artar.</summary>
public sealed class BildirimTakibi
{
    private readonly HashSet<string> _okunan = new();

    public IReadOnlyList<Bildirim> Bildirimler { get; private set; } = Array.Empty<Bildirim>();

    public int OkunmamisSayisi => Bildirimler.Count(b => !_okunan.Contains(b.Anahtar));

    public void Guncelle(IReadOnlyList<Bildirim> yeni)
    {
        Bildirimler = yeni;
        // Artık listede olmayanlar unutulur; sonradan geri gelirse yeniden okunmamış sayılır.
        _okunan.IntersectWith(yeni.Select(b => b.Anahtar));
    }

    public bool Okunmamis(Bildirim b) => !_okunan.Contains(b.Anahtar);

    public void HepsiniOkunduYap()
    {
        foreach (var b in Bildirimler) _okunan.Add(b.Anahtar);
    }
}
