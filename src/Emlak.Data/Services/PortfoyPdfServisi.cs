using System.Globalization;
using Emlak.Data.Models;
using Emlak.Shared;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Emlak.Data.Services;

public class PortfoyPdfServisi
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private readonly DosyaDepolama _depo;

    static PortfoyPdfServisi() { QuestPDF.Settings.License = LicenseType.Community; }

    public PortfoyPdfServisi(DosyaDepolama depo) { _depo = depo; }

    public byte[] Uret(Musteri musteri, string emlakciAdi, IReadOnlyList<Ilan> ilanlar, string genelUrl, DateTime simdiUtc)
    {
        var tarih = Zaman.YerelDen(simdiUtc).ToString("d MMMM yyyy", Tr);
        return Document.Create(doc =>
        {
            doc.Page(p =>
            {
                p.Size(PageSizes.A4);
                p.Margin(50);
                p.DefaultTextStyle(t => t.FontSize(12));
                p.Content().Column(c =>
                {
                    c.Spacing(14);
                    c.Item().PaddingTop(200).Text("Emlak Portföyü").FontSize(36).Bold().FontColor(Colors.Blue.Darken3);
                    c.Item().Text($"Sayın {musteri.AdSoyad}").FontSize(22);
                    c.Item().Text($"{ilanlar.Count} ilan sizin için seçildi.").FontSize(14);
                    c.Item().Text($"Tarih: {tarih}").FontSize(14);
                    c.Item().Text($"Emlak danışmanı: {emlakciAdi}").FontSize(14);
                });
            });

            foreach (var ilan in ilanlar)
            {
                var link = $"{genelUrl.TrimEnd('/')}/i/{ilan.HerkeseAcikKod}";
                var foto = IlkFoto(ilan);
                var qr = new PngByteQRCode(new QRCodeGenerator().CreateQrCode(link, QRCodeGenerator.ECCLevel.M)).GetGraphic(8);
                doc.Page(p =>
                {
                    p.Size(PageSizes.A4);
                    p.Margin(40);
                    p.DefaultTextStyle(t => t.FontSize(11));
                    p.Content().Column(c =>
                    {
                        c.Spacing(10);
                        c.Item().Height(250).Element(e =>
                        {
                            if (foto is not null) e.Image(foto).FitArea();
                            else e.Background(Colors.Grey.Lighten3).AlignCenter().AlignMiddle().Text("Fotoğraf yok").FontColor(Colors.Grey.Darken1);
                        });
                        c.Item().Text(ilan.Baslik).FontSize(20).Bold();
                        c.Item().Text(Fiyat(ilan)).FontSize(18).Bold().FontColor(Colors.Blue.Darken3);
                        c.Item().Text($"{ilan.Mahalle}{(string.IsNullOrEmpty(ilan.Mahalle) ? "" : ", ")}{ilan.Ilce} / {ilan.Il}").FontColor(Colors.Grey.Darken2);
                        c.Item().Table(t =>
                        {
                            t.ColumnsDefinition(cd => { cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); });
                            void Hucre(string baslik, string? deger)
                            {
                                t.Cell().Padding(3).Text(baslik).Bold();
                                t.Cell().Padding(3).Text(string.IsNullOrEmpty(deger) ? "-" : deger);
                            }
                            Hucre("Tür", ilan.Tur == IlanTuru.Satilik ? "Satılık" : "Kiralık");
                            Hucre("Tip", ilan.Tip switch { IlanTipi.Daire => "Daire", IlanTipi.Villa => "Villa", IlanTipi.Arsa => "Arsa", _ => "İşyeri" });
                            Hucre("Oda", ilan.OdaSayisi);
                            Hucre("Brüt m²", ilan.M2?.ToString());
                            Hucre("Bina yaşı", ilan.BinaYasi?.ToString());
                            Hucre("Kat", ilan.Kat?.ToString());
                        });
                        if (!string.IsNullOrWhiteSpace(ilan.Aciklama))
                            c.Item().Text(ilan.Aciklama.Length > 1200 ? ilan.Aciklama[..1200] + "…" : ilan.Aciklama);
                        c.Item().PaddingTop(10).Row(r =>
                        {
                            r.ConstantItem(110).Image(qr);
                            r.RelativeItem().PaddingLeft(10).AlignMiddle().Column(cc =>
                            {
                                cc.Item().Text("İlan sayfası").Bold();
                                cc.Item().Text(link).FontSize(10).FontColor(Colors.Blue.Darken2);
                                cc.Item().Text("Detaylar ve randevu için QR kodu okutun.").FontSize(10);
                            });
                        });
                    });
                });
            }
        }).GeneratePdf();
    }

    private static string Fiyat(Ilan i) =>
        i.Fiyat.ToString("N0", Tr) + " ₺" + (i.Tur == IlanTuru.Kiralik ? " / ay" : "");

    private byte[]? IlkFoto(Ilan ilan)
    {
        var f = ilan.Fotograflar.OrderBy(x => x.Sira).ThenBy(x => x.Id).FirstOrDefault();
        if (f is null) return null;
        var yol = _depo.TamYol(f.DosyaYolu);
        return yol is not null && File.Exists(yol) ? File.ReadAllBytes(yol) : null;
    }
}
