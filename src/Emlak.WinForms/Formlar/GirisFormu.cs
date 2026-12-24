using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;
using Emlak.Data;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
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
    private readonly SimpleButton _girisDugme = new() { Text = "Giriş yap" };
    private readonly Label _girisSonuc = new();

    private readonly TextEdit _kayitAdSoyad = new();
    private readonly TextEdit _kayitTelefon = new();
    private readonly TextEdit _kayitAd = new();
    private readonly TextEdit _kayitSifre = new();
    private readonly TextEdit _kayitSifreTekrar = new();
    private readonly SimpleButton _kayitDugme = new() { Text = "Hesap oluştur" };
    private readonly Label _kayitSonuc = new();

    private readonly SegmentSecici _sekmeler = new("Giriş yap", "Yeni hesap");
    private readonly TableLayoutPanel _girisSayfasi;
    private readonly TableLayoutPanel _kayitSayfasi;

    public Kullanici? Emlakci { get; private set; }

    public GirisFormu(ServisFabrikasi fabrika, string? sonKullaniciAdi = null)
    {
        _fabrika = fabrika ?? throw new ArgumentNullException(nameof(fabrika));
        AutoScaleMode = AutoScaleMode.None; // ölçüler aşağıda bir kez LogicalToDeviceUnits ile büyütülür
        Text = "Emlak Portföy - Giriş";
        Icon = Tasarim.UygulamaSimgesi();
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle; // FixedDialog başlık çubuğunda simge göstermez
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = LogicalToDeviceUnits(new Size(840, 510));

        foreach (var s in new[] { _girisSifre, _kayitSifre, _kayitSifreTekrar }) s.Properties.UseSystemPasswordChar = true;
        _girisAd.Text = sonKullaniciAdi ?? "";

        _girisSayfasi = Sayfa(1);
        Aciklama(_girisSayfasi, "Kendi emlakçı hesabınızla giriş yapın.");
        Alanlar(_girisSayfasi, ("Kullanıcı adı", _girisAd));
        Alanlar(_girisSayfasi, ("Şifre", _girisSifre));
        Bitir(_girisSayfasi, _girisDugme, _girisSonuc);

        _kayitSayfasi = Sayfa(2);
        Aciklama(_kayitSayfasi, "Adınız ve telefonunuz, ilanlarınızı haritada gören diğer emlakçılara ve müşterilere gösterilir.");
        Alanlar(_kayitSayfasi, ("Ad soyad", _kayitAdSoyad), ("Telefon", _kayitTelefon));
        Alanlar(_kayitSayfasi, ("Kullanıcı adı", _kayitAd));
        Alanlar(_kayitSayfasi, ("Şifre", _kayitSifre), ("Şifre (tekrar)", _kayitSifreTekrar));
        Bitir(_kayitSayfasi, _kayitDugme, _kayitSonuc);
        _kayitSayfasi.Visible = false;

        // Seçici sekme durağı değildir (odak çizgisi yok); klavyeyle Ctrl+Tab ile geçilir.
        _sekmeler.TabStop = false;
        _sekmeler.BackColor = Color.White;
        SeciciKoseleriniKirp();
        _sekmeler.SizeChanged += (_, _) => SeciciKoseleriniKirp();
        _sekmeler.SeciliDegisti += (_, _) => SayfayiGoster();
        var sekmeSatiri = new Panel { Dock = DockStyle.Top, Height = _sekmeler.Height + LogicalToDeviceUnits(18), BackColor = Color.White };
        sekmeSatiri.Controls.Add(_sekmeler);

        var sag = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = this.Bosluk(48, 40, 48, 20) };
        sag.Controls.Add(_girisSayfasi);
        sag.Controls.Add(_kayitSayfasi);
        sag.Controls.Add(sekmeSatiri);

        Controls.Add(sag);
        Controls.Add(new MarkaPaneli { Dock = DockStyle.Left, Width = LogicalToDeviceUnits(320) });
        AcceptButton = _girisDugme;

        _girisDugme.Click += async (_, _) => await GirisAsync();
        _kayitDugme.Click += async (_, _) => await KayitAsync();
        Shown += (_, _) => { Activate(); IlkAlanaOdaklan(); };
    }

    // ---------------- Yerleşim ----------------

    private TableLayoutPanel Sayfa(int sutun)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = sutun, RowCount = 0, BackColor = Color.White };
        for (int i = 0; i < sutun; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / sutun));
        return t;
    }

    private int SatirEkle(TableLayoutPanel t, int yukseklik)
    {
        t.RowStyles.Add(yukseklik > 0 ? new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(yukseklik)) : new RowStyle(SizeType.Percent, 100f));
        return t.RowCount++;
    }

    private static void EtiketAyarla(Label e, Font yazi, Color renk, ContentAlignment hiza)
    {
        e.Dock = DockStyle.Fill;
        e.Margin = System.Windows.Forms.Padding.Empty;
        e.Font = yazi;
        e.ForeColor = renk;
        e.TextAlign = hiza;
        e.UseMnemonic = false;
    }

    private void Aciklama(TableLayoutPanel t, string metin)
    {
        var e = new Label { Text = metin };
        EtiketAyarla(e, Tasarim.Font(9.75f), Tasarim.YaziSoluk, ContentAlignment.TopLeft);
        t.Controls.Add(e, 0, SatirEkle(t, 44));
        t.SetColumnSpan(e, t.ColumnCount);
    }

    /// <summary>Etiketi üstünde duran bir satır alan ekler; satırdaki tek alan tüm genişliği kaplar.</summary>
    private void Alanlar(TableLayoutPanel t, params (string Etiket, TextEdit Kutu)[] alanlar)
    {
        var etiketSatiri = SatirEkle(t, 24);
        var kutuSatiri = SatirEkle(t, 52);
        for (int i = 0; i < alanlar.Length; i++)
        {
            var (metin, kutu) = alanlar[i];
            var ara = LogicalToDeviceUnits(8);
            var bosluk = new System.Windows.Forms.Padding(i == 0 ? 0 : ara, 0, i < alanlar.Length - 1 ? ara : 0, 0);
            var e = new Label { Text = metin };
            EtiketAyarla(e, Tasarim.Yari(9.5f), Tasarim.Yazi, ContentAlignment.MiddleLeft);
            e.Margin = bosluk;

            kutu.Properties.AutoHeight = false;
            kutu.Properties.Appearance.Font = Tasarim.Font(10.5f);
            kutu.Properties.Appearance.Options.UseFont = true;
            kutu.AccessibleName = metin;
            kutu.Dock = DockStyle.Fill;
            kutu.Margin = new System.Windows.Forms.Padding(bosluk.Left, 0, bosluk.Right, LogicalToDeviceUnits(14));

            t.Controls.Add(e, i, etiketSatiri);
            t.Controls.Add(kutu, i, kutuSatiri);
            if (alanlar.Length > 1) continue;
            t.SetColumnSpan(e, t.ColumnCount);
            t.SetColumnSpan(kutu, t.ColumnCount);
        }
    }

    /// <summary>Tam genişlikte ana düğme ve altında satır içi sonuç/hata metni.</summary>
    private void Bitir(TableLayoutPanel t, SimpleButton dugme, Label sonuc)
    {
        UiYardimcisi.DugmeStili(dugme, birincil: true);
        dugme.Dock = DockStyle.Fill;
        dugme.Margin = this.Bosluk(0, 6, 0, 0);
        t.Controls.Add(dugme, 0, SatirEkle(t, 50));
        t.SetColumnSpan(dugme, t.ColumnCount);

        EtiketAyarla(sonuc, Tasarim.Font(9.75f), Tasarim.Tehlike, ContentAlignment.TopLeft);
        sonuc.Margin = this.Bosluk(0, 12, 0, 0);
        t.Controls.Add(sonuc, 0, SatirEkle(t, 0));
        t.SetColumnSpan(sonuc, t.ColumnCount);
    }

    /// <summary>Seçici kendi köşelerini sayfa zemini (gri) ile boyar; beyaz alanda köşeler görünmesin diye hap biçiminde kırpılır.</summary>
    private void SeciciKoseleriniKirp()
    {
        using var yol = Tasarim.Yuvarlak(new RectangleF(0, 0, _sekmeler.Width, _sekmeler.Height), _sekmeler.Height / 2f);
        _sekmeler.Region = new Region(yol);
    }

    private void SayfayiGoster()
    {
        var kayit = _sekmeler.SeciliIndeks == 1;
        _kayitSayfasi.Visible = kayit;
        _girisSayfasi.Visible = !kayit;
        AcceptButton = kayit ? _kayitDugme : _girisDugme;
        IlkAlanaOdaklan();
    }

    private void IlkAlanaOdaklan()
    {
        if (_sekmeler.SeciliIndeks == 1) _kayitAdSoyad.Focus();
        else (string.IsNullOrEmpty(_girisAd.Text) ? _girisAd : _girisSifre).Focus();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is (Keys.Control | Keys.Tab) or (Keys.Control | Keys.Shift | Keys.Tab))
        {
            _sekmeler.SeciliIndeks = 1 - _sekmeler.SeciliIndeks;
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Esc pencereyi kapatır (ayrı bir "Çıkış" düğmesi olmadan, CancelButton ile aynı davranış).</summary>
    protected override bool ProcessDialogKey(Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            return true;
        }
        return base.ProcessDialogKey(keyData);
    }

    /// <summary>Soldaki teal marka alanı: logo, uygulama adı ve tek satırlık tanım.</summary>
    private sealed class MarkaPaneli : Control
    {
        public MarkaPaneli()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 0 || Height <= 0) return;
            var g = e.Graphics;
            int B(int deger) => LogicalToDeviceUnits(deger);
            using (var zemin = new LinearGradientBrush(ClientRectangle, Tasarim.Birincil, Tasarim.BirincilKoyu, 90f))
                g.FillRectangle(zemin, ClientRectangle);

            var x = B(40);
            var y = (Height - B(196)) / 2;
            var genislik = Width - 2 * x;
            FormDuzeni.LogoCiz(g, new RectangleF(x, y, B(68), B(68)), ters: true);
            const TextFormatFlags bicim = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.WordBreak;
            TextRenderer.DrawText(g, "Emlak Portföy", Tasarim.Font(20f, FontStyle.Bold), new Rectangle(x, y + B(90), genislik, B(42)), Color.White, bicim);
            TextRenderer.DrawText(g, "İlan, müşteri ve randevularınız tek yerde.", Tasarim.Font(10.5f), new Rectangle(x, y + B(138), genislik, B(58)), Tasarim.BirincilAcik, bicim);
        }
    }

    // ---------------- İşlemler ----------------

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
            if (k is null)
            {
                Goster(_girisSonuc, "Kullanıcı adı veya şifre hatalı.", false);
                _girisSifre.Focus();
                _girisSifre.SelectAll();
            }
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
    private async Task CalistirAsync(SimpleButton dugme, Label sonuc, Func<EmlakDbContext, Task<Kullanici?>> islem)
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

    private static void Goster(Label etiket, string metin, bool? basarili)
    {
        etiket.Text = metin;
        etiket.ForeColor = basarili switch
        {
            true => Tasarim.Yesil,
            false => Tasarim.Tehlike,
            _ => Tasarim.YaziSoluk
        };
    }
}
