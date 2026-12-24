using System.ComponentModel;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;

namespace Emlak.WinForms.Raporlar;

/// <summary>
/// Tablo biçimindeki raporların ortak atası (kalıtım + generic): DevExpress XtraReport tamamen kodla kurulur (tasarımcı dosyası yok).
/// Yapı: rapor başlığı (başlık + alt başlık), sayfa başlığı (sütun adları), ayrıntı (XRTable satırı, veriye bağlı),
/// rapor altı (toplam) ve sayfa altı (tarih + sayfa numarası).
/// </summary>
public abstract class TabloRaporu<TSatir> : XtraReport
{
    /// <summary>Sütun tanımı: başlık, veri alanı, göreli genişlik, hizalama, isteğe bağlı biçim (ör. "{0:N0}").</summary>
    protected sealed record Sutun(string Baslik, string Alan, double Agirlik, TextAlignment Hiza, string? Bicim = null);

    private const float SatirYuksekligi = 24f;

    protected TabloRaporu(IReadOnlyList<TSatir> satirlar, IReadOnlyList<Sutun> sutunlar, string baslik, string altBaslik, string altToplam)
    {
        ArgumentNullException.ThrowIfNull(satirlar);

        PaperKind = DevExpress.Drawing.Printing.DXPaperKind.A4;
        Landscape = true;
        Margins = new System.Drawing.Printing.Margins(40, 40, 40, 40);
        DataSource = satirlar.ToList();

        float genislik = PageWidth - Margins.Left - Margins.Right;

        Bands.Add(RaporBasligi(baslik, altBaslik, genislik));
        Bands.Add(SayfaBasligi(sutunlar, genislik));
        Bands.Add(Ayrinti(sutunlar, genislik));
        Bands.Add(RaporAlti(altToplam, genislik));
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

    private static Band SayfaBasligi(IReadOnlyList<Sutun> sutunlar, float genislik)
    {
        var band = new PageHeaderBand { HeightF = SatirYuksekligi + 4f };
        var tablo = TabloKur(genislik, t =>
        {
            var satir = new XRTableRow { Weight = 1D };
            foreach (var s in sutunlar)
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

    private static Band Ayrinti(IReadOnlyList<Sutun> sutunlar, float genislik)
    {
        var band = new DetailBand { HeightF = SatirYuksekligi };
        band.Controls.Add(TabloKur(genislik, t =>
        {
            var satir = new XRTableRow { Weight = 1D };
            foreach (var s in sutunlar)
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

    private static Band RaporAlti(string metin, float genislik)
    {
        var band = new ReportFooterBand { HeightF = 34f };
        band.Controls.Add(new XRLabel
        {
            Text = metin,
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
