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
        ClientSize = new Size(760, 420);
        MinimizeBox = false;
        ShowInTaskbar = false;

        var baslik = new LabelControl
        {
            Text = $"\"{ilanBaslik}\" ilanı kaydedildi. Aşağıdaki {musteriler.Count} müşterinin kriterleri bu ilanla örtüşüyor; onlara bildirmek isteyebilirsiniz.",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.Vertical,
            Padding = new Padding(8)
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

        var kapat = new SimpleButton { Text = "Kapat", Width = 100, Height = 32, DialogResult = DialogResult.OK };
        var alt = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = new Padding(12, 8, 12, 8) };
        var akis = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent };
        akis.Controls.Add(kapat);
        alt.Controls.Add(akis);

        Controls.Add(grid);
        Controls.Add(baslik);
        Controls.Add(alt);
        grid.BringToFront();
        AcceptButton = kapat;
    }
}
