using Emlak.Data.Services;
using Emlak.Shared;

namespace Emlak.WinForms.Core.Modeller;

/// <summary>Görüşme geçmişi satırı.</summary>
public sealed class GorusmeSatiri : SatirModeli<GorusmeDto>
{
    public GorusmeSatiri(GorusmeDto g) : base(g.Id, g)
    {
        Tarih = Zaman.YerelDen(g.Tarih);
        Tur = TurEtiketi(g.Tur);
        Not = g.Not ?? "";
        HatirlatmaAcik = g.SonrakiArama is not null && !g.HatirlatmaTamam;
        SonrakiArama = g.SonrakiArama is not { } gun ? "" : $"{gun:dd.MM.yyyy}{(g.HatirlatmaTamam ? " ✓" : "")}";
    }

    public DateTime Tarih { get; }
    public string Tur { get; }
    public string Not { get; }
    /// <summary>Planlanan arama günü; tamamlandıysa yanında onay işareti.</summary>
    public string SonrakiArama { get; }
    public bool HatirlatmaAcik { get; }

    public static string TurEtiketi(GorusmeTuru t) => t switch
    {
        GorusmeTuru.Arama => "Arama",
        GorusmeTuru.Ziyaret => "Ziyaret",
        GorusmeTuru.Mesaj => "Mesaj",
        _ => "Not"
    };
}
