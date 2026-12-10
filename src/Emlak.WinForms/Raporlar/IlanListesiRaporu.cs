using System.ComponentModel;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Raporlar;

/// <summary>
/// İlan listesi raporu: DevExpress XtraReport tamamen kodla kurulur (tasarımcı dosyası yok).
/// Yapı: rapor başlığı (başlık + alt başlık), sayfa başlığı (sütun adları), ayrıntı (XRTable satırı, veriye bağlı),
/// rapor altı (toplam) ve sayfa altı (tarih + sayfa numarası).
/// </summary>
public sealed class IlanListesiRaporu : XtraReport
{
    /// <summary>Sütun tanımı: başlık, veri alanı, göreli genişlik, hizalama, isteğe bağlı biçim (ör. "{0:N0}").</summary>
    private sealed record Sutun(string Baslik, string Alan, double Agirlik, TextAlignment Hiza, string? Bicim = null);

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

    private const float SatirYuksekligi = 24f;

    public IlanListesiRaporu(IReadOnlyList<IlanSatiri> satirlar, string baslik, string altBaslik)
    {
        ArgumentNullException.ThrowIfNull(satirlar);

        PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4;
        Landscape = true;
        Margins = new System.Drawing.Printing.Margins(40, 40, 40, 40);
        DataSource = satirlar.ToList();

        float genislik = PageWidth - Margins.Left - Margins.Right;

        Bands.Add(RaporBasligi(baslik, altBaslik, genislik));
        Bands.Add(SayfaBasligi(genislik));
        Bands.Add(Ayrinti(genislik));
        Bands.Add(RaporAlti(satirlar.Count, genislik));
        Bands.Add(SayfaAlti(genislik));
    }

    private static Band RaporBasligi(string baslik, string altBaslik, float genislik)
    {
        var band = new ReportHeaderBand { HeightF = 70f };
        band.Controls.Add(new XRLabel
        {
            Text = baslik,
            Font = new Font("Segoe UI", 18f, FontStyle.Bold),
            LeftF = 0, TopF = 0, WidthF = genislik, HeightF = 36f,
            TextAlignment = TextAlignment.MiddleLeft
        });
        band.Controls.Add(new XRLabel
        {
            Text = altBaslik,
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.DimGray,
            LeftF = 0, TopF = 38f, WidthF = genislik, HeightF = 22f,
            TextAlignment = TextAlignment.MiddleLeft
        });
        return band;
    }

    private static Band SayfaBasligi(float genislik)
    {
        var band = new PageHeaderBand { HeightF = SatirYuksekligi + 4f };
        var tablo = TabloKur(genislik, t =>
        {
            var satir = new XRTableRow { Weight = 1D };
            foreach (var s in Sutunlar)
            {
                satir.Cells.Add(new XRTableCell
                {
                    Text = s.Baslik,
                    Weight = s.Agirlik,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    BackColor = Color.FromArgb(230, 234, 240),
                    Borders = BorderSide.All,
                    BorderColor = Color.Silver,
                    TextAlignment = s.Hiza,
                    Padding = new PaddingInfo(4, 4, 0, 0)
                });
            }
            t.Rows.Add(satir);
        });
        tablo.TopF = 2f;
        band.Controls.Add(tablo);
        return band;
    }

    private static Band Ayrinti(float genislik)
    {
        var band = new DetailBand { HeightF = SatirYuksekligi };
        band.Controls.Add(TabloKur(genislik, t =>
        {
            var satir = new XRTableRow { Weight = 1D };
            foreach (var s in Sutunlar)
            {
                var hucre = new XRTableCell
                {
                    Weight = s.Agirlik,
                    Font = new Font("Segoe UI", 9f),
                    Borders = BorderSide.All,
                    BorderColor = Color.Silver,
                    TextAlignment = s.Hiza,
                    Padding = new PaddingInfo(4, 4, 0, 0)
                };
                if (s.Bicim is null) hucre.DataBindings.Add("Text", null, s.Alan);
                else hucre.DataBindings.Add("Text", null, s.Alan, s.Bicim);
                satir.Cells.Add(hucre);
            }
            t.Rows.Add(satir);
        }));
        return band;
    }

    private static Band RaporAlti(int adet, float genislik)
    {
        var band = new ReportFooterBand { HeightF = 34f };
        band.Controls.Add(new XRLabel
        {
            Text = $"Toplam {adet} ilan",
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            LeftF = 0, TopF = 8f, WidthF = genislik, HeightF = 22f,
            TextAlignment = TextAlignment.MiddleRight
        });
        return band;
    }

    private static Band SayfaAlti(float genislik)
    {
        var band = new PageFooterBand { HeightF = 30f };
        band.Controls.Add(new XRPageInfo
        {
            PageInfo = PageInfo.DateTime,
            Format = "{0:dd.MM.yyyy HH:mm}",
            LeftF = 0, TopF = 4f, WidthF = genislik / 2, HeightF = 20f,
            TextAlignment = TextAlignment.MiddleLeft
        });
        band.Controls.Add(new XRPageInfo
        {
            PageInfo = PageInfo.NumberOfTotal,
            Format = "Sayfa {0} / {1}",
            LeftF = genislik / 2, TopF = 4f, WidthF = genislik / 2, HeightF = 20f,
            TextAlignment = TextAlignment.MiddleRight
        });
        return band;
    }

    private static XRTable TabloKur(float genislik, Action<XRTable> satirlariEkle)
    {
        var tablo = new XRTable { WidthF = genislik, HeightF = SatirYuksekligi, LeftF = 0, TopF = 0 };
        ((ISupportInitialize)tablo).BeginInit();
        satirlariEkle(tablo);
        ((ISupportInitialize)tablo).EndInit();
        return tablo;
    }
}
