using DevExpress.XtraPrinting;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Raporlar;

/// <summary>Kazanç raporu: kapatılan satış ve kiralamalar, altta toplam komisyon.</summary>
public sealed class KazancRaporu : TabloRaporu<SatisSatiri>
{
    private static readonly Sutun[] Sutunlar =
    {
        new("Tarih", nameof(SatisSatiri.Tarih), 1.0, TextAlignment.MiddleLeft, "{0:dd.MM.yyyy}"),
        new("İlan", nameof(SatisSatiri.IlanBaslik), 4.0, TextAlignment.MiddleLeft),
        new("İşlem", nameof(SatisSatiri.Tur), 1.0, TextAlignment.MiddleLeft),
        new("Alıcı / kiracı", nameof(SatisSatiri.AliciAd), 2.0, TextAlignment.MiddleLeft),
        new("Son fiyat (₺)", nameof(SatisSatiri.SonFiyat), 1.5, TextAlignment.MiddleRight, "{0:N0}"),
        new("Komisyon (₺)", nameof(SatisSatiri.Komisyon), 1.4, TextAlignment.MiddleRight, "{0:N0}")
    };

    public KazancRaporu(IReadOnlyList<SatisSatiri> satirlar, string altBaslik)
        : base(satirlar, Sutunlar, "Kazanç Raporu", altBaslik,
            $"{satirlar.Count} kayıt  |  Toplam komisyon: {Bicimlendirici.Para(satirlar.Sum(s => s.Komisyon))}") { }
}
