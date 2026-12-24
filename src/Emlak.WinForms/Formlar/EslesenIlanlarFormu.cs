using DevExpress.XtraEditors;
using Emlak.WinForms.Altyapi;

namespace Emlak.WinForms.Formlar;

/// <summary>Seçili müşteri için EslesenIlanlarPaneli'ni barındıran pencere.</summary>
public sealed class EslesenIlanlarFormu : XtraForm
{
    private readonly EslesenIlanlarPaneli _panel;
    private readonly int _musteriId;
    private readonly string _musteriAdi;

    public EslesenIlanlarFormu(UygulamaBaglami baglam, int musteriId, string musteriAdi)
    {
        _musteriId = musteriId;
        _musteriAdi = musteriAdi;
        Text = $"Eşleşen ilanlar - {musteriAdi}";
        StartPosition = FormStartPosition.CenterParent;
        this.BoyutAyarla(1040, 600);
        MinimizeBox = false;
        ShowInTaskbar = false;

        _panel = new EslesenIlanlarPaneli(baglam);
        Padding = this.Bosluk(16, 12, 16, 12);
        Controls.Add(_panel);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await _panel.MusteriyiYukleAsync(_musteriId, _musteriAdi);
    }
}
