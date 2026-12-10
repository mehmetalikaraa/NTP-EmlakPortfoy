using Emlak.Shared;
using Emlak.Api.Endpoints;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Emlak.Api.Pages;

/// <summary>Sitenin ana sayfası: filtreli, sıralı, sayfalı aktif ilan listesi. Ana sayfa görüntülemesi sayılmaz.</summary>
public class IndexModel : PageModel
{
    public const int SayfaBoyutu = 20;
    private readonly IVitrinServisi _vitrin;
    private readonly IConfiguration _cfg;
    public IndexModel(IVitrinServisi vitrin, IConfiguration cfg) { _vitrin = vitrin; _cfg = cfg; }

    // Tüm filtreler GET parametresidir (paylaşılabilir URL). Hatalı değerler yok sayılır (null kalır).
    [BindProperty(Name = "q", SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(Name = "il", SupportsGet = true)] public string? Il { get; set; }
    [BindProperty(Name = "ilce", SupportsGet = true)] public string? Ilce { get; set; }
    [BindProperty(Name = "tur", SupportsGet = true)] public string? TurDeger { get; set; }
    [BindProperty(Name = "tip", SupportsGet = true)] public string? TipDeger { get; set; }
    [BindProperty(Name = "oda", SupportsGet = true)] public string? Oda { get; set; }
    [BindProperty(Name = "min", SupportsGet = true)] public decimal? Min { get; set; }
    [BindProperty(Name = "max", SupportsGet = true)] public decimal? Max { get; set; }
    [BindProperty(Name = "minm2", SupportsGet = true)] public int? MinM2 { get; set; }
    [BindProperty(Name = "maxm2", SupportsGet = true)] public int? MaxM2 { get; set; }
    [BindProperty(Name = "sirala", SupportsGet = true)] public string? SiralaDeger { get; set; }
    [BindProperty(Name = "sayfa", SupportsGet = true)] public int Sayfa { get; set; } = 1;

    public IlanTuru? Tur { get; private set; }
    public IlanTipi? Tip { get; private set; }
    public VitrinSiralama Siralama { get; private set; }
    public SayfaliSonuc<VitrinIlanOzeti> Sonuc { get; private set; } = new(new(), 0, 1, SayfaBoyutu);
    public VitrinSecenekleri Secenekler { get; private set; } = new(new(), new(), new());
    public int SayfaSayisi => Math.Max(1, (int)Math.Ceiling(Sonuc.Toplam / (double)SayfaBoyutu));
    public bool FiltreVar { get; private set; }
    public string BaslikMetni { get; private set; } = "Satılık ve kiralık ilanlar";
    public string AciklamaMetni { get; private set; } = "";
    public string KanonikUrl { get; private set; } = "";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Temizle();
        Tur = TurDeger?.ToLowerInvariant() switch { "satilik" => IlanTuru.Satilik, "kiralik" => IlanTuru.Kiralik, _ => null };
        Tip = Enum.TryParse<IlanTipi>(TipDeger, true, out var tp) && Enum.IsDefined(tp) ? tp : null;
        Siralama = SiralaDeger switch { "fiyat-artan" => VitrinSiralama.FiyatArtan, "fiyat-azalan" => VitrinSiralama.FiyatAzalan, _ => VitrinSiralama.Yeni };
        SiralaDeger = Siralama switch { VitrinSiralama.FiyatArtan => "fiyat-artan", VitrinSiralama.FiyatAzalan => "fiyat-azalan", _ => "" };
        if (Sayfa < 1) Sayfa = 1;

        var filtre = new VitrinFiltre
        {
            Il = Il, Ilce = Ilce, Tur = Tur, Tip = Tip, MinFiyat = Min, MaxFiyat = Max, Oda = Oda,
            MinM2 = MinM2, MaxM2 = MaxM2, Metin = Q, Siralama = Siralama
        };
        FiltreVar = FiltreParametreleri(sirala: false).Any();
        Secenekler = await _vitrin.SeceneklerAsync(ct);
        Sonuc = await _vitrin.AraAsync(filtre, Sayfa, SayfaBoyutu, ct);
        Sayfa = Sonuc.Sayfa;

        var konum = !string.IsNullOrWhiteSpace(Ilce) ? $"{Ilce}" : !string.IsNullOrWhiteSpace(Il) ? Il : null;
        var turMetni = Tur switch { IlanTuru.Satilik => "Satılık", IlanTuru.Kiralik => "Kiralık", _ => "Satılık ve kiralık" };
        var tipMetni = Tip is { } t ? " " + VitrinYardimci.Tip(t).ToLower(VitrinYardimci.Tr) : "";
        BaslikMetni = konum is null ? $"{turMetni}{tipMetni} ilanlar" : $"{konum} {turMetni.ToLower(VitrinYardimci.Tr)}{tipMetni} ilanlar";
        BaslikMetni = char.ToUpper(BaslikMetni[0], VitrinYardimci.Tr) + BaslikMetni[1..];
        AciklamaMetni = $"{BaslikMetni}: {Sonuc.Toplam} ilan. Fiyat, oda sayısı ve konuma göre filtreleyin, beğendiğiniz ilan için online randevu alın.";
        KanonikUrl = PortfoyEndpoints.GenelUrl(HttpContext, _cfg) + "/";
        return Page();
    }

    private void Temizle()
    {
        static string? T(string? s, int max) { s = s?.Trim(); return string.IsNullOrEmpty(s) ? null : s.Length > max ? s[..max] : s; }
        Q = T(Q, 80); Il = T(Il, 60); Ilce = T(Ilce, 60); Oda = T(Oda, 10); TurDeger = T(TurDeger, 10); TipDeger = T(TipDeger, 10);
        if (Min is < 0) Min = null; if (Max is < 0) Max = null; if (MinM2 is < 0) MinM2 = null; if (MaxM2 is < 0) MaxM2 = null;
    }

    /// <summary>Boş olmayan filtre parametreleri (adres ve gizli alanlar için).</summary>
    public IEnumerable<(string Ad, string Deger)> FiltreParametreleri(bool sirala)
    {
        var c = System.Globalization.CultureInfo.InvariantCulture;
        if (Q != null) yield return ("q", Q);
        if (TurDeger != null && Tur != null) yield return ("tur", Tur == IlanTuru.Satilik ? "satilik" : "kiralik");
        if (Tip != null) yield return ("tip", Tip.Value.ToString().ToLowerInvariant());
        if (Il != null) yield return ("il", Il);
        if (Ilce != null) yield return ("ilce", Ilce);
        if (Oda != null) yield return ("oda", Oda);
        if (Min != null) yield return ("min", Min.Value.ToString("0.##", c));
        if (Max != null) yield return ("max", Max.Value.ToString("0.##", c));
        if (MinM2 != null) yield return ("minm2", MinM2.Value.ToString(c));
        if (MaxM2 != null) yield return ("maxm2", MaxM2.Value.ToString(c));
        if (sirala && !string.IsNullOrEmpty(SiralaDeger)) yield return ("sirala", SiralaDeger);
    }

    public string SayfaUrl(int n)
    {
        var parcalar = FiltreParametreleri(sirala: true).Select(p => $"{Uri.EscapeDataString(p.Ad)}={Uri.EscapeDataString(p.Deger)}").ToList();
        if (n > 1) parcalar.Add("sayfa=" + n);
        return parcalar.Count == 0 ? "/" : "/?" + string.Join("&", parcalar);
    }

    /// <summary>Gösterilecek sayfa numaraları; 0 = boşluk (…).</summary>
    public IEnumerable<int> SayfaNumaralari()
    {
        var son = SayfaSayisi; var su = Sonuc.Sayfa; int onceki = 0;
        foreach (var n in Enumerable.Range(1, son).Where(n => n == 1 || n == son || Math.Abs(n - su) <= 2))
        {
            if (onceki != 0 && n - onceki > 1) yield return 0;
            yield return n; onceki = n;
        }
    }
}
