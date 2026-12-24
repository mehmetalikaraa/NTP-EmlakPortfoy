using DevExpress.XtraPrinting;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Raporlar;

/// <summary>İlan listesi raporu (yatay A4).</summary>
public sealed class IlanListesiRaporu : TabloRaporu<IlanSatiri>
{
    private static readonly Sutun[] Sutunlar =
    {
        new("Başlık", nameof(IlanSatiri.Baslik), 4.0, TextAlignment.MiddleLeft),
        new("Tür", nameof(IlanSatiri.Tur), 0.9, TextAlignment.MiddleLeft),
        new("Tip", nameof(IlanSatiri.Tip), 0.9, TextAlignment.MiddleLeft),
        new("Fiyat (₺)", nameof(IlanSatiri.Fiyat), 1.5, TextAlignment.MiddleRight, "{0:N0}"),
        new("Konum", nameof(IlanSatiri.Konum), 2.6, TextAlignment.MiddleLeft),
        new("Oda", nameof(IlanSatiri.OdaSayisi), 0.7, TextAlignment.MiddleCenter),
        new("m²", nameof(IlanSatiri.M2), 0.8, TextAlignment.MiddleRight),
        new("Durum", nameof(IlanSatiri.Durum), 1.0, TextAlignment.MiddleLeft),
        new("Görüntülenme", nameof(IlanSatiri.Goruntulenme), 1.1, TextAlignment.MiddleRight)
    };

    public IlanListesiRaporu(IReadOnlyList<IlanSatiri> satirlar, string baslik, string altBaslik)
        : base(satirlar, Sutunlar, baslik, altBaslik, $"Toplam {satirlar.Count} ilan") { }
}
