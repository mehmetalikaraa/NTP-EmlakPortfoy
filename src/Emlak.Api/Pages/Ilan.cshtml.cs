using Emlak.Shared;
using Emlak.Api.Endpoints;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Api.Pages;

public class IlanModel : PageModel
{
    private static readonly TimeSpan TekrarSuresi = TimeSpan.FromMinutes(30);
    private readonly EmlakDbContext _db;
    private readonly TimeProvider _zaman;
    private readonly IConfiguration _cfg;
    public IlanModel(EmlakDbContext db, TimeProvider zaman, IConfiguration cfg) { _db = db; _zaman = zaman; _cfg = cfg; }

    public Ilan Ilan { get; private set; } = null!;
    /// <summary>Doğrulanmış fotoğraf URL'leri (sıralı).</summary>
    public List<string> Fotolar { get; private set; } = new();
    public bool FavoriMi { get; private set; }
    public FiyatDususu? Dusus { get; private set; }
    public string MinTarih { get; private set; } = "";
    public string MaksTarih { get; private set; } = "";
    public string TemelUrl { get; private set; } = "";
    public string KanonikUrl => TemelUrl + "/i/" + Ilan.HerkeseAcikKod;

    public async Task<IActionResult> OnGetAsync(string kod)
    {
        // Yalnızca aktif ilanlar yayındadır; satıldı/kiralandı/pasif ve olmayan kodlar aynı 404'ü verir.
        // EvSahibi bilerek Include edilmez; sayfa ilan alanlarını, fotoğrafları ve ilanın emlakçısının adını/telefonunu kullanır.
        var ilan = await _db.Ilanlar.Include(i => i.Fotograflar).Include(i => i.Emlakci).FirstOrDefaultAsync(i => i.HerkeseAcikKod == kod && i.Durum == IlanDurumu.Aktif);
        if (ilan is null) return NotFound();
        Ilan = ilan;
        Fotolar = ilan.Fotograflar.OrderBy(f => f.Sira).ThenBy(f => f.Id).Select(f => VitrinYardimci.FotoUrl(f.DosyaYolu)).OfType<string>().ToList();
        TemelUrl = PortfoyEndpoints.GenelUrl(HttpContext, _cfg);

        var z = GenelEndpoints.ZiyaretciKodu(HttpContext);
        var simdi = _zaman.GetUtcNow().UtcDateTime;
        var sinir = simdi - TekrarSuresi;
        if (!await _db.Goruntulenmeler.AnyAsync(g => g.IlanId == ilan.Id && g.ZiyaretciKodu == z && g.Tarih > sinir))
        {
            _db.Goruntulenmeler.Add(new Goruntulenme { IlanId = ilan.Id, ZiyaretciKodu = z, Tarih = simdi });
            await _db.SaveChangesAsync();
            // Sayaç atomik artırılır (eşzamanlı ziyaretlerde kayıp olmaz).
            await _db.Ilanlar.Where(i => i.Id == ilan.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.GoruntulenmeSayisi, i => i.GoruntulenmeSayisi + 1));
            ilan.GoruntulenmeSayisi++;
        }
        Dusus = FiyatKurallari.Dusus(ilan.Fiyat, await _db.FiyatGecmisi.AsNoTracking().Where(f => f.IlanId == ilan.Id).ToListAsync(), simdi);
        FavoriMi = await _db.Favoriler.AnyAsync(f => f.IlanId == ilan.Id && f.ZiyaretciKodu == z);
        var bugun = Zaman.YerelTarih(simdi);
        MinTarih = bugun.ToString("yyyy-MM-dd");
        MaksTarih = bugun.AddDays(SlotServisi.MaksimumGunIleri).ToString("yyyy-MM-dd");
        return Page();
    }
}
