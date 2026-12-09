using Emlak.Api.Data;
using Emlak.Api.Endpoints;
using Emlak.Api.Models;
using Emlak.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Emlak.Api.Pages;

public class IlanModel : PageModel
{
    private static readonly TimeSpan TekrarSuresi = TimeSpan.FromMinutes(30);
    private readonly EmlakDbContext _db;
    private readonly TimeProvider _zaman;
    public IlanModel(EmlakDbContext db, TimeProvider zaman) { _db = db; _zaman = zaman; }

    public Ilan Ilan { get; private set; } = null!;
    public bool FavoriMi { get; private set; }
    public int FavoriSayisi { get; private set; }
    public bool RandevuAlinabilir => Ilan.Durum == IlanDurumu.Aktif;
    public string MinTarih { get; private set; } = "";
    public string MaksTarih { get; private set; } = "";

    public async Task<IActionResult> OnGetAsync(string kod)
    {
        var ilan = await _db.Ilanlar.Include(i => i.Fotograflar).FirstOrDefaultAsync(i => i.HerkeseAcikKod == kod);
        if (ilan is null || ilan.Durum == IlanDurumu.Pasif) return NotFound();
        Ilan = ilan;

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
        FavoriMi = await _db.Favoriler.AnyAsync(f => f.IlanId == ilan.Id && f.ZiyaretciKodu == z);
        FavoriSayisi = await _db.Favoriler.CountAsync(f => f.IlanId == ilan.Id);
        var bugun = Services.Zaman.YerelTarih(simdi);
        MinTarih = bugun.ToString("yyyy-MM-dd");
        MaksTarih = bugun.AddDays(Services.SlotServisi.MaksimumGunIleri).ToString("yyyy-MM-dd");
        return Page();
    }
}
