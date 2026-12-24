using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using Emlak.Data.Services;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Modeller;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>Yeni eklenen ilana kriterleri uyan müşterileri uyum yüzdesiyle listeler.</summary>
public sealed class YeniIlanEslesmeFormu : XtraForm
{
    public YeniIlanEslesmeFormu(string ilanBaslik, IReadOnlyList<EslesenMusteri> musteriler)
    {
        Text = "Bu ilana uyan müşteriler";
        StartPosition = FormStartPosition.CenterParent;
        this.BoyutAyarla(760, 420);
        MinimizeBox = false;
        ShowInTaskbar = false;

        var baslik = new LabelControl
        {
            Text = $"\"{ilanBaslik}\" ilanı kaydedildi. Aşağıdaki {musteriler.Count} müşterinin kriterleri bu ilanla örtüşüyor; onlara bildirmek isteyebilirsiniz.",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Padding = this.Bosluk(16, 14, 16, 12)
        };

        var grid = UiYardimcisi.GridOlustur(out var view);
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowAutoFilterRow = false;
        UiYardimcisi.Kolon(view, nameof(EslesenMusteriSatiri.AdSoyad), "Müşteri", 180);
        UiYardimcisi.Kolon(view, nameof(EslesenMusteriSatiri.Telefon), "Telefon", 110);
        UiYardimcisi.Kolon(view, nameof(EslesenMusteriSatiri.Butce), "Bütçe", 180);
        UiYardimcisi.YuzdeCubuguKolonu(grid, view, nameof(EslesenMusteriSatiri.Uyum), "Uyum", 140);
        view.SortInfo.Add(view.Columns[nameof(EslesenMusteriSatiri.Uyum)], DevExpress.Data.ColumnSortOrder.Descending);
        grid.DataSource = musteriler.Select(m => new EslesenMusteriSatiri(m)).ToList();

        var kapat = FormDuzeni.SonucDugmesi("Kapat", DialogResult.OK);
        var alt = FormDuzeni.AltCubuk(new Control[] { kapat });

        Controls.Add(grid);
        Controls.Add(baslik);
        Controls.Add(alt);
        grid.BringToFront();
        AcceptButton = kapat;
    }
}
