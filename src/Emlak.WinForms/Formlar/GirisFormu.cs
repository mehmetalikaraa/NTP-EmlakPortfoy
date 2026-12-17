using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using DevExpress.XtraTab;
using Emlak.Data;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Servisler;

namespace Emlak.WinForms.Formlar;

/// <summary>
/// Emlakçı girişi ve yeni hesap açma. Her emlakçı kendi hesabıyla girer; ilanlar herkese görünür ama yalnızca
/// sahibi düzenler, müşteri ve randevular yalnızca sahibine görünür. Başarılı olunca <see cref="Emlakci"/> dolar.
/// </summary>
public sealed class GirisFormu : XtraForm
{
    private readonly ServisFabrikasi _fabrika;

    private readonly TextEdit _girisAd = new();
    private readonly TextEdit _girisSifre = new();
    private readonly SimpleButton _girisDugme = new() { Text = "Giriş yap", Width = 140, Height = 32 };
    private readonly LabelControl _girisSonuc = new() { AutoSizeMode = LabelAutoSizeMode.Vertical };

    private readonly TextEdit _kayitAdSoyad = new();
    private readonly TextEdit _kayitTelefon = new();
    private readonly TextEdit _kayitAd = new();
    private readonly TextEdit _kayitSifre = new();
    private readonly TextEdit _kayitSifreTekrar = new();
    private readonly SimpleButton _kayitDugme = new() { Text = "Hesap oluştur", Width = 140, Height = 32 };
    private readonly LabelControl _kayitSonuc = new() { AutoSizeMode = LabelAutoSizeMode.Vertical };

    public Kullanici? Emlakci { get; private set; }

    public GirisFormu(ServisFabrikasi fabrika, string? sonKullaniciAdi = null)
    {
        _fabrika = fabrika ?? throw new ArgumentNullException(nameof(fabrika));
        Text = "Emlakçı girişi";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(460, 400);

        foreach (var s in new[] { _girisSifre, _kayitSifre, _kayitSifreTekrar }) s.Properties.UseSystemPasswordChar = true;
        _girisAd.Text = sonKullaniciAdi ?? "";

        var sekmeler = new XtraTabControl { Dock = DockStyle.Fill };
        var giris = sekmeler.TabPages.Add("Giriş yap");
        var kayit = sekmeler.TabPages.Add("Yeni hesap");

        var g = new LayoutControl { Dock = DockStyle.Fill };
        g.BeginUpdate();
        g.AddItem("", Aciklama("Kendi emlakçı hesabınızla giriş yapın.")).TextVisible = false;
        g.AddItem("Kullanıcı adı", _girisAd);
        g.AddItem("Şifre", _girisSifre);
        g.AddItem("", _girisDugme).TextVisible = false;
        g.AddItem("", _girisSonuc).TextVisible = false;
        g.EndUpdate();
        giris.Controls.Add(g);

        var k = new LayoutControl { Dock = DockStyle.Fill };
        k.BeginUpdate();
        k.AddItem("", Aciklama("Adınız ve telefonunuz, ilanlarınızı haritada gören diğer emlakçılara ve müşterilere gösterilir.")).TextVisible = false;
        k.AddItem("Ad soyad", _kayitAdSoyad);
        k.AddItem("Telefon", _kayitTelefon);
        k.AddItem("Kullanıcı adı", _kayitAd);
        k.AddItem("Şifre", _kayitSifre);
        k.AddItem("Şifre (tekrar)", _kayitSifreTekrar);
        k.AddItem("", _kayitDugme).TextVisible = false;
        k.AddItem("", _kayitSonuc).TextVisible = false;
        k.EndUpdate();
        kayit.Controls.Add(k);

        var iptal = new SimpleButton { Text = "Çıkış", Width = 100, Height = 32, DialogResult = DialogResult.Cancel };
        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent };
        dugmeler.Controls.Add(iptal);
        var alt = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = BorderStyles.NoBorder, Padding = new System.Windows.Forms.Padding(12, 8, 12, 8) };
        alt.Controls.Add(dugmeler);

        Controls.Add(sekmeler);
        Controls.Add(alt);
        sekmeler.BringToFront();
        CancelButton = iptal;
        AcceptButton = _girisDugme;
        sekmeler.SelectedPageChanged += (_, _) => AcceptButton = sekmeler.SelectedTabPage == kayit ? _kayitDugme : _girisDugme;

        _girisDugme.Click += async (_, _) => await GirisAsync();
        _kayitDugme.Click += async (_, _) => await KayitAsync();
        Shown += (_, _) => (string.IsNullOrEmpty(_girisAd.Text) ? _girisAd : _girisSifre).Focus();
    }

    private static LabelControl Aciklama(string metin)
    {
        var l = new LabelControl { Text = metin, AutoSizeMode = LabelAutoSizeMode.Vertical };
        l.Appearance.ForeColor = Color.DimGray;
        return l;
    }

    private async Task GirisAsync()
    {
        if (string.IsNullOrWhiteSpace(_girisAd.Text) || string.IsNullOrEmpty(_girisSifre.Text))
        {
            Goster(_girisSonuc, "Kullanıcı adı ve şifreyi girin.", false);
            return;
        }
        await CalistirAsync(_girisDugme, _girisSonuc, async db =>
        {
            var k = await new HesapServisi(db).GirisAsync(_girisAd.Text, _girisSifre.Text);
            if (k is null) Goster(_girisSonuc, "Kullanıcı adı veya şifre hatalı.", false);
            return k;
        });
    }

    private async Task KayitAsync()
    {
        if (_kayitSifre.Text != _kayitSifreTekrar.Text)
        {
            Goster(_kayitSonuc, "Şifreler aynı değil.", false);
            return;
        }
        var dto = new KayitDto
        {
            AdSoyad = _kayitAdSoyad.Text.Trim(), Telefon = _kayitTelefon.Text.Trim(),
            KullaniciAdi = _kayitAd.Text.Trim(), Sifre = _kayitSifre.Text
        };
        await CalistirAsync(_kayitDugme, _kayitSonuc, async db => await new HesapServisi(db).KayitOlAsync(dto));
    }

    /// <summary>İşlemi oturumsuz bir DbContext ile çalıştırır; hesap dönerse formu OK ile kapatır.</summary>
    private async Task CalistirAsync(SimpleButton dugme, LabelControl sonuc, Func<EmlakDbContext, Task<Kullanici?>> islem)
    {
        dugme.Enabled = false;
        UseWaitCursor = true;
        Goster(sonuc, "Lütfen bekleyin…", null);
        try
        {
            await using var db = _fabrika.ContextFactory.CreateDbContext();
            if (await islem(db) is { } k)
            {
                Emlakci = k;
                DialogResult = DialogResult.OK;
                Close();
            }
        }
        catch (Exception e)
        {
            Goster(sonuc, HataCevirici.Cevir(e), false);
        }
        finally
        {
            if (!IsDisposed) { UseWaitCursor = false; dugme.Enabled = true; }
        }
    }

    private static void Goster(LabelControl etiket, string metin, bool? basarili)
    {
        etiket.Text = metin;
        etiket.Appearance.ForeColor = basarili switch
        {
            true => Color.FromArgb(21, 128, 61),
            false => Color.FromArgb(185, 28, 28),
            _ => SystemColors.ControlText
        };
    }
}
