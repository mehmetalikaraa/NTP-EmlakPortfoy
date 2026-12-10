using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using Emlak.WinForms.Core.Ayarlar;
using Emlak.WinForms.Core.Servisler;

namespace Emlak.WinForms.Formlar;

/// <summary>PostgreSQL bağlantı bilgilerini alır; "Bağlantıyı dene" ile gerçek bağlantıyı sınar. Kaydet, yalnızca başarılı deneme sonrası etkindir.</summary>
public sealed class BaglantiAyarlariForm : XtraForm
{
    private readonly TextEdit _sunucu = new();
    private readonly SpinEdit _port = new();
    private readonly TextEdit _veritabani = new();
    private readonly TextEdit _kullanici = new();
    private readonly TextEdit _parola = new();
    private readonly CheckEdit _parolayiKaydet = new() { Text = "Parolayı bu bilgisayarda hatırla" };
    private readonly LabelControl _sonuc = new() { AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly SimpleButton _dene = new() { Text = "Bağlantıyı dene", Width = 140, Height = 32 };
    private readonly SimpleButton _tamam = new() { Text = "Kaydet ve bağlan", Width = 150, Height = 32, Enabled = false };
    private readonly SimpleButton _iptal = new() { Text = "Vazgeç", Width = 100, Height = 32, DialogResult = DialogResult.Cancel };

    public BaglantiAyarlariForm(BaglantiAyarlari? baslangic = null, string? bilgiMesaji = null)
    {
        Text = "Veritabanı bağlantısı";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(520, 430);

        var b = baslangic ?? new BaglantiAyarlari();
        _sunucu.Text = b.Sunucu;
        _port.Properties.MinValue = 1;
        _port.Properties.MaxValue = 65535;
        _port.Properties.IsFloatValue = false;
        _port.Properties.Increment = 1;
        _port.Value = b.Port;
        _veritabani.Text = b.Veritabani;
        _kullanici.Text = b.Kullanici;
        _parola.Properties.UseSystemPasswordChar = true;
        _parola.Text = b.Parola;

        var yerlesim = new LayoutControl { Dock = DockStyle.Fill };
        yerlesim.BeginUpdate();
        if (!string.IsNullOrWhiteSpace(bilgiMesaji))
        {
            var bilgi = new LabelControl { Text = bilgiMesaji, AutoSizeMode = LabelAutoSizeMode.Vertical };
            bilgi.Appearance.ForeColor = Color.FromArgb(180, 83, 9);
            yerlesim.AddItem("", bilgi).TextVisible = false;
        }
        yerlesim.AddItem("Sunucu", _sunucu);
        yerlesim.AddItem("Port", _port);
        yerlesim.AddItem("Veritabanı", _veritabani);
        yerlesim.AddItem("Kullanıcı", _kullanici);
        yerlesim.AddItem("Parola", _parola);
        yerlesim.AddItem("", _parolayiKaydet).TextVisible = false;
        yerlesim.AddItem("", _sonuc).TextVisible = false;
        yerlesim.EndUpdate();

        _dene.Click += async (_, _) => await DeneAsync();
        _tamam.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };

        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent };
        dugmeler.Controls.Add(_iptal);
        dugmeler.Controls.Add(_tamam);
        dugmeler.Controls.Add(_dene);
        var alt = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = BorderStyles.NoBorder, Padding = new System.Windows.Forms.Padding(12, 8, 12, 8) };
        alt.Controls.Add(dugmeler);

        Controls.Add(yerlesim);
        Controls.Add(alt);
        yerlesim.BringToFront();
        CancelButton = _iptal;

        // Alan değişince önceki deneme geçersiz sayılır.
        foreach (var k in new TextEdit[] { _sunucu, _veritabani, _kullanici, _parola, _port })
            k.EditValueChanged += (_, _) => { _tamam.Enabled = false; _sonuc.Text = ""; };
    }

    /// <summary>Kullanıcının girdiği ayarlar (OK ile kapandıktan sonra).</summary>
    public BaglantiAyarlari Ayarlar => new()
    {
        Sunucu = _sunucu.Text.Trim(),
        Port = (int)_port.Value,
        Veritabani = _veritabani.Text.Trim(),
        Kullanici = _kullanici.Text.Trim(),
        Parola = _parola.Text
    };

    public bool ParolayiKaydet => _parolayiKaydet.Checked;

    private async Task DeneAsync()
    {
        var ayar = Ayarlar;
        var hatalar = ayar.Dogrula();
        if (hatalar.Count > 0)
        {
            Goster(string.Join(" ", hatalar), basarili: false);
            return;
        }

        _dene.Enabled = false;
        UseWaitCursor = true;
        Goster("Bağlanılıyor…", basarili: null);
        try
        {
            var (ok, mesaj) = await VeritabaniBaglantisi.DeneAsync(ayar.BaglantiDizesiOlustur());
            Goster(mesaj, ok);
            _tamam.Enabled = ok;
        }
        finally
        {
            UseWaitCursor = false;
            _dene.Enabled = true;
        }
    }

    private void Goster(string metin, bool? basarili)
    {
        _sonuc.Text = metin;
        _sonuc.Appearance.ForeColor = basarili switch
        {
            true => Color.FromArgb(21, 128, 61),
            false => Color.FromArgb(185, 28, 28),
            _ => SystemColors.ControlText
        };
    }
}
