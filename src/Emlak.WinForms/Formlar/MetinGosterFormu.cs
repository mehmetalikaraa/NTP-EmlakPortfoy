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
        this.BoyutAyarla(640, 420);
        MinimizeBox = false;
        ShowInTaskbar = false;

        _metin.Text = metin;
        _metin.Properties.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
        _metin.Properties.WordWrap = true;

        var kopyala = FormDuzeni.Dugme("Panoya kopyala", () =>
        {
            try { Clipboard.SetText(_metin.Text); }
            catch (System.Runtime.InteropServices.ExternalException) { XtraMessageBox.Show("Pano şu anda kullanılamıyor.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            return Task.CompletedTask;
        }, birincil: true);
        var kapat = FormDuzeni.SonucDugmesi("Kapat", DialogResult.OK);
        var alt = FormDuzeni.AltCubuk(new Control[] { kapat, kopyala });

        Controls.Add(_metin);
        Controls.Add(alt);
        _metin.BringToFront();
        AcceptButton = kapat;
    }
}
