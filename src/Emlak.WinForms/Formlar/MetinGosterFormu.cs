using DevExpress.XtraEditors;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>Uzun bir metni (ör. yapay zekanın yazdığı müşteri notu) düzenlenebilir biçimde gösterir ve panoya kopyalama sunar.</summary>
public sealed class MetinGosterFormu : XtraForm
{
    private readonly MemoEdit _metin = new() { Dock = DockStyle.Fill };

    public MetinGosterFormu(string baslik, string metin)
    {
        Text = baslik;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(640, 420);
        MinimizeBox = false;
        ShowInTaskbar = false;

        _metin.Text = metin;
        _metin.Properties.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
        _metin.Properties.WordWrap = true;

        var kopyala = new SimpleButton { Text = "Panoya kopyala", Width = 140, Height = 32 };
        kopyala.Click += (_, _) =>
        {
            try { Clipboard.SetText(_metin.Text); }
            catch (System.Runtime.InteropServices.ExternalException) { XtraMessageBox.Show("Pano şu anda kullanılamıyor.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        var kapat = new SimpleButton { Text = "Kapat", Width = 100, Height = 32, DialogResult = DialogResult.OK };

        var akis = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent };
        akis.Controls.Add(kapat);
        akis.Controls.Add(kopyala);
        var alt = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = new Padding(12, 8, 12, 8) };
        alt.Controls.Add(akis);

        Controls.Add(_metin);
        Controls.Add(alt);
        _metin.BringToFront();
        AcceptButton = kapat;
    }
}
