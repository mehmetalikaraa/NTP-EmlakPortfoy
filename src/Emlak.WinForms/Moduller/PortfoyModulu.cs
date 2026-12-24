using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Formlar;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Moduller;

/// <summary>Portföy PDF sihirbazı: müşteri seç, uyan ilanları işaretle, PDF (ve isteğe bağlı AI notu) üret.</summary>
public sealed class PortfoyModulu : ModulKontrolu
{
    private readonly LookUpEdit _musteri = new() { Width = Tasarim.Olcek(320) };
    private readonly EslesenIlanlarPaneli _panel;

    public PortfoyModulu(UygulamaBaglami baglam) : base(baglam, "Portföy PDF")
    {
        _panel = new EslesenIlanlarPaneli(baglam);

        _musteri.Properties.DisplayMember = nameof(Secenek<int>.Etiket);
        _musteri.Properties.ValueMember = nameof(Secenek<int>.Deger);
        _musteri.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek<int>.Etiket), "Müşteri"));
        _musteri.Properties.ShowHeader = false;
        _musteri.Properties.NullText = "Müşteri seçin…";
        _musteri.EditValueChanged += async (_, _) => await MusteriDegistiAsync();

        var akis = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Tasarim.Olcek(40), FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent };
        akis.Controls.Add(new LabelControl { Text = "Müşteri:", Margin = Tasarim.Olcek(new Padding(0, 10, 8, 0)), AutoSizeMode = LabelAutoSizeMode.Default });
        _musteri.Margin = Tasarim.Olcek(new Padding(0, 4, 0, 0));
        akis.Controls.Add(_musteri);

        IcerikAlani.Controls.Add(_panel);
        IcerikAlani.Controls.Add(akis);
        _panel.BringToFront();
    }

    protected override async Task VeriYukleAsync()
    {
        var secili = _musteri.EditValue as int?;
        var musteriler = await Baglam.Servisler.CalistirAsync((k, ct) => k.Musteriler.ListeleAsync(null, ct));
        _musteri.Properties.DataSource = musteriler.Select(m => new Secenek<int>(m.AdSoyad, m.Id)).ToList();
        // Seçili müşteri hâlâ varsa eşleşmeler yeniden hesaplanır (EditValue aynı kaldığı için olay tetiklenmez).
        if (secili is { } id && musteriler.FirstOrDefault(m => m.Id == id) is { } m)
            await _panel.MusteriyiYukleAsync(id, m.AdSoyad);
        else
        {
            _musteri.EditValue = null;
            await _panel.MusteriyiYukleAsync(null);
        }
    }

    private async Task MusteriDegistiAsync()
    {
        if (_musteri.EditValue is int id)
            await _panel.MusteriyiYukleAsync(id, _musteri.Text);
        else
            await _panel.MusteriyiYukleAsync(null);
    }
}
