using DevExpress.XtraEditors;
using Emlak.WinForms.Altyapi;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>Yapay zekanın önerdiği metni, varsa mevcut metinle yan yana gösterir; kullanıcı düzenleyip kabul eder ya da vazgeçer.</summary>
public sealed class AiOnizlemeFormu : XtraForm
{
    private readonly MemoEdit _oneri = new() { Dock = DockStyle.Fill };

    /// <summary>Kullanıcının (düzenlemiş olabileceği) son metin.</summary>
    public string Metin => _oneri.Text.Trim();

    public AiOnizlemeFormu(string mevcut, string oneri)
    {
        Text = "Yapay zekanın önerisi";
        StartPosition = FormStartPosition.CenterParent;
        this.BoyutAyarla(680, string.IsNullOrWhiteSpace(mevcut) ? 340 : 520);
        MinimizeBox = false;
        ShowInTaskbar = false;

        _oneri.Text = oneri;
        _oneri.Properties.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
        _oneri.Properties.WordWrap = true;

        var kullan = FormDuzeni.SonucDugmesi("Bu metni kullan", DialogResult.OK, birincil: true);
        var vazgec = FormDuzeni.SonucDugmesi("Vazgeç", DialogResult.Cancel);
        var alt = FormDuzeni.AltCubuk(new Control[] { vazgec, kullan });

        var oneriBaslik = new LabelControl { Text = "Önerilen metin (kabul etmeden önce düzenleyebilirsiniz):", Dock = DockStyle.Top, Padding = new Padding(8, 8, 8, 4) };
        // WinForms dock sırası: dizinde sonda olan önce yerleşir. Üstten alta: şu anki başlık, şu anki metin, öneri başlığı, öneri (Fill).
        Controls.Add(_oneri);
        Controls.Add(oneriBaslik);
        if (!string.IsNullOrWhiteSpace(mevcut))
        {
            var eski = new MemoEdit { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(150), Text = mevcut };
            eski.Properties.ReadOnly = true;
            eski.Properties.WordWrap = true;
            eski.Properties.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            var eskiBaslik = new LabelControl { Text = "Şu anki açıklama:", Dock = DockStyle.Top, Padding = new Padding(8, 8, 8, 4) };
            Controls.Add(eski);
            Controls.Add(eskiBaslik);
        }
        Controls.Add(alt);
        _oneri.BringToFront();
        AcceptButton = kullan;
        CancelButton = vazgec;
    }
}
