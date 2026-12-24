using System.IO;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>
/// İlan detayı: üstte oklarla gezilen fotoğraf galerisi, altında tüm bilgiler ve açıklama.
/// Buradan randevu verilir, müşteri için PDF hazırlanır, ilan düzenlenir ve fotoğraflar yönetilir.
/// </summary>
public sealed class IlanDetayFormu : XtraForm
{
    private readonly UygulamaBaglami _baglam;
    private readonly int _ilanId;
    private Ilan? _ilan;
    private List<IlanFotografi> _fotolar = new();
    private int _fotoSira;
    private int _fotoIstegi; // hızlı gezinirken geç gelen eski fotoğraf yenisini ezmesin
    private bool _kapandi;

    private readonly PictureEdit _foto = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _onceki = new() { Text = "‹", Dock = DockStyle.Left, Width = 48 };
    private readonly SimpleButton _sonraki = new() { Text = "›", Dock = DockStyle.Right, Width = 48 };
    private readonly LabelControl _fotoSayaci = new() { Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.None, Height = 22 };

    private readonly LabelControl _baslik = new() { AutoSizeMode = LabelAutoSizeMode.Vertical, Dock = DockStyle.Top };
    private readonly LabelControl _fiyat = new() { AutoSizeMode = LabelAutoSizeMode.Vertical, Dock = DockStyle.Top };
    /// <summary>Yalnızca fiyatı değişmiş kendi ilanında görünür; tıklayınca geçmişi açar.</summary>
    private readonly LabelControl _fiyatGecmisi = new() { AutoSizeMode = LabelAutoSizeMode.Vertical, Dock = DockStyle.Top, Visible = false, Cursor = Cursors.Hand };
    private List<FiyatDegisimi> _fiyatlar = new();
    private readonly LabelControl _konum = new() { AutoSizeMode = LabelAutoSizeMode.Vertical, Dock = DockStyle.Top };
    private readonly TableLayoutPanel _bilgiler = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, BackColor = Color.Transparent };
    private readonly LabelControl _sahipBlogu = new();
    private readonly MemoEdit _aciklama = new() { Dock = DockStyle.Fill };

    private readonly SimpleButton _randevu;
    private readonly SimpleButton _pdf;
    private readonly SimpleButton _duzenle;
    private readonly SimpleButton _fotograflar;

    /// <summary>Pencere açıkken ilan ya da fotoğrafları değiştiyse true (liste yenilenir).</summary>
    public bool Degisti { get; private set; }

    public IlanDetayFormu(UygulamaBaglami baglam, int ilanId)
    {
        _baglam = baglam;
        _ilanId = ilanId;

        Text = "İlan detayı";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(940, 820);
        MinimumSize = new Size(760, 640);
        MinimizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;

        // ---- Galeri ----
        _foto.Properties.SizeMode = PictureSizeMode.Zoom;
        _foto.Properties.ShowMenu = false;
        _foto.Properties.ReadOnly = true;
        _foto.Properties.NullText = " ";
        _foto.Properties.Appearance.BackColor = Color.FromArgb(30, 32, 36);
        _onceki.Appearance.Font = _sonraki.Appearance.Font = new Font("Segoe UI", 22f, FontStyle.Bold);
        _onceki.Click += (_, _) => FotoGit(-1);
        _sonraki.Click += (_, _) => FotoGit(+1);
        _fotoSayaci.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        _fotoSayaci.Appearance.TextOptions.VAlignment = VertAlignment.Center;

        var galeri = new PanelControl { Dock = DockStyle.Top, Height = 400, BorderStyle = BorderStyles.NoBorder };
        galeri.Controls.Add(_foto);
        galeri.Controls.Add(_onceki);
        galeri.Controls.Add(_sonraki);
        galeri.Controls.Add(_fotoSayaci);
        _foto.BringToFront();

        // ---- Bilgiler ----
        _baslik.Appearance.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
        _baslik.Appearance.ForeColor = Color.FromArgb(19, 52, 112);
        _baslik.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _fiyat.Appearance.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
        _fiyat.Appearance.ForeColor = Color.FromArgb(176, 0, 32);
        _fiyat.Padding = new Padding(0, 4, 0, 0);
        _fiyatGecmisi.Appearance.Font = Tasarim.Font(9.75f, FontStyle.Underline);
        _fiyatGecmisi.Appearance.ForeColor = Tasarim.Birincil;
        _fiyatGecmisi.Click += (_, _) =>
        {
            using var f = new MetinGosterFormu("Fiyat geçmişi", FiyatGecmisiMetni.Liste(_fiyatlar));
            f.ShowDialog(this);
        };
        _konum.Appearance.Font = new Font("Segoe UI", 10f);
        _konum.Appearance.ForeColor = Color.DimGray;
        _konum.Padding = new Padding(0, 2, 0, 8);
        for (int i = 0; i < 4; i++)
            _bilgiler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

        _sahipBlogu.Dock = DockStyle.Top;
        _sahipBlogu.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _sahipBlogu.Padding = new Padding(10, 8, 10, 8);
        _sahipBlogu.Appearance.BackColor = Tasarim.BirincilAcik;
        _sahipBlogu.Appearance.ForeColor = Tasarim.Yazi;
        _sahipBlogu.Appearance.Options.UseBackColor = true;
        _sahipBlogu.Visible = false;
        _aciklama.Properties.ReadOnly = true;
        _aciklama.Properties.ScrollBars = ScrollBars.Vertical;
        var aciklamaBaslik = new LabelControl { Text = "Açıklama", Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = new Padding(0, 10, 0, 4) };
        aciklamaBaslik.Appearance.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        var bilgiPaneli = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder, Padding = new Padding(16, 10, 16, 6) };
        bilgiPaneli.Controls.Add(_aciklama);
        bilgiPaneli.Controls.Add(aciklamaBaslik);
        bilgiPaneli.Controls.Add(_sahipBlogu);
        bilgiPaneli.Controls.Add(_bilgiler);
        bilgiPaneli.Controls.Add(_konum);
        bilgiPaneli.Controls.Add(_fiyatGecmisi);
        bilgiPaneli.Controls.Add(_fiyat);
        bilgiPaneli.Controls.Add(_baslik);
        _aciklama.BringToFront();

        // ---- Düğmeler ----
        _randevu = UiYardimcisi.Dugme("Randevu ver", RandevuVerAsync, 130, birincil: true);
        _pdf = UiYardimcisi.Dugme("Müşteri için PDF", PdfAsync, 150);
        var whatsapp = UiYardimcisi.Dugme("WhatsApp", async () => { if (_ilan is not null) await WhatsAppGonderici.IlanGonderAsync(this, _baglam, _ilan); }, 110);
        var duzenle = _duzenle = UiYardimcisi.Dugme("Düzenle", DuzenleAsync, 110);
        var fotograflar = _fotograflar = UiYardimcisi.Dugme("Fotoğraflar", FotograflarAsync, 120);
        var kapat = new SimpleButton { Text = "Kapat", Width = 100, Height = 32, DialogResult = DialogResult.Cancel };

        var akis = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent };
        akis.Controls.AddRange(new Control[] { _randevu, _pdf, whatsapp, duzenle, fotograflar });
        var sag = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 110, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent };
        sag.Controls.Add(kapat);
        var alt = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = BorderStyles.NoBorder, Padding = new Padding(12, 10, 12, 8) };
        alt.Controls.Add(akis);
        alt.Controls.Add(sag);

        Controls.Add(bilgiPaneli);
        Controls.Add(galeri);
        Controls.Add(alt);
        bilgiPaneli.BringToFront();
        CancelButton = kapat;
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await YukleAsync();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Left) { FotoGit(-1); e.Handled = true; }
        else if (e.KeyCode == Keys.Right) { FotoGit(+1); e.Handled = true; }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _kapandi = true;
        FotoTemizle();
        base.OnFormClosed(e);
    }

    private async Task YukleAsync()
    {
        try
        {
            UseWaitCursor = true;
            var (ilan, sahipAdi, fiyatlar) = await _baglam.Servisler.CalistirAsync(async (k, ct) =>
            {
                var i = await k.Ilanlar.GetirAsync(_ilanId, ct);
                string? ad = null;
                if (i.EvSahibiId is { } sid)
                    ad = (await k.EvSahipleri.ListeleAsync(ct)).FirstOrDefault(s => s.Id == sid) is { } es ? SahipMetni(es) : null;
                var gecmis = _baglam.BenimMi(i) ? await new FiyatGecmisiServisi(k.Db).ListeleAsync(_ilanId, ct) : new List<FiyatDegisimi>();
                return (i, ad, gecmis);
            });
            if (_kapandi || IsDisposed) return;
            _ilan = ilan;
            _fiyatlar = fiyatlar;
            _fiyatGecmisi.Text = FiyatGecmisiMetni.Kisa(fiyatlar);
            _fiyatGecmisi.Visible = fiyatlar.Count > 0;
            Doldur(ilan, sahipAdi);
        }
        catch (Exception ex)
        {
            if (_kapandi || IsDisposed) return;
            _baglam.Mesajlar.Hata(HataCevirici.Cevir(ex));
            Close();
        }
        finally
        {
            if (!IsDisposed) UseWaitCursor = false;
        }
    }

    /// <summary>Ev sahibinin adı, telefonu, e-postası ve notu alt alta (detay penceresindeki "Ev sahibi" bloğu).</summary>
    private static string SahipMetni(EvSahibi s)
    {
        var satirlar = new List<string> { s.AdSoyad };
        if (!string.IsNullOrWhiteSpace(s.Telefon)) satirlar.Add("Telefon: " + s.Telefon);
        if (!string.IsNullOrWhiteSpace(s.Email)) satirlar.Add("E-posta: " + s.Email);
        if (!string.IsNullOrWhiteSpace(s.Not)) satirlar.Add("Not: " + s.Not);
        return string.Join(Environment.NewLine, satirlar);
    }

    private void Doldur(Ilan i, string? sahipAdi)
    {
        Text = $"İlan detayı - {i.Baslik}";
        // Başka emlakçının ilanı yalnızca görüntülenir: düzenleme, fotoğraf ve randevu sahibine aittir.
        var benim = _baglam.BenimMi(i);
        _duzenle.Visible = _fotograflar.Visible = _randevu.Visible = benim;
        var emlakci = benim ? "Siz" : string.Join(" · ", new[] { i.Emlakci?.AdSoyad, i.Emlakci?.Telefon }.Where(s => !string.IsNullOrWhiteSpace(s)));
        _baslik.Text = i.Baslik;
        _fiyat.Text = i.Fiyat.ToString("#,##0", Bicimlendirici.Tr) + " TL";
        _konum.Text = string.Join(" / ", new[] { i.Il, i.Ilce, i.Mahalle }.Where(s => !string.IsNullOrWhiteSpace(s)));

        _bilgiler.SuspendLayout();
        _bilgiler.Controls.Clear();
        _bilgiler.RowStyles.Clear();
        var alanlar = new (string, string)[]
        {
            ("Durum", Etiketler.Durum(i.Durum)),
            ("Satılık / Kiralık", Etiketler.Tur(i.Tur)),
            ("Emlak tipi", Etiketler.Tip(i.Tip)),
            ("Oda sayısı", Bicimlendirici.Oda(i.OdaSayisi)),
            ("Metrekare", Bicimlendirici.Metrekare(i.M2)),
            ("Bina yaşı", i.BinaYasi?.ToString() ?? "-"),
            ("Kat", i.Kat?.ToString() ?? "-"),
            ("Emlakçı", Bicimlendirici.Bos(emlakci)),
            ("İlan tarihi", Bicimlendirici.Tarih(i.OlusturmaTarihi)),
            ("Görüntülenme", i.GoruntulenmeSayisi.ToString("N0", Bicimlendirici.Tr)),
            ("İlan kodu", Bicimlendirici.Bos(i.HerkeseAcikKod)),
            ("Fotoğraf", i.Fotograflar.Count.ToString()),
        };
        _bilgiler.RowCount = (alanlar.Length + 1) / 2;
        for (int n = 0; n < alanlar.Length; n++)
        {
            var (etiket, deger) = alanlar[n];
            var e = new LabelControl { Text = etiket, Margin = new Padding(0, 4, 8, 4) };
            e.Appearance.ForeColor = Color.DimGray;
            var d = new LabelControl { Text = deger, Margin = new Padding(0, 4, 16, 4) };
            d.Appearance.Font = new Font(d.Appearance.Font, FontStyle.Bold);
            _bilgiler.Controls.Add(e, (n % 2) * 2, n / 2);
            _bilgiler.Controls.Add(d, (n % 2) * 2 + 1, n / 2);
        }
        _bilgiler.ResumeLayout();

        _sahipBlogu.Text = benim && sahipAdi is not null ? "Ev sahibi" + Environment.NewLine + sahipAdi : "";
        _sahipBlogu.Visible = _sahipBlogu.Text.Length > 0;

        _aciklama.Text = string.IsNullOrWhiteSpace(i.Aciklama) ? "(Açıklama girilmemiş)" : i.Aciklama;

        _fotolar = i.Fotograflar.OrderBy(f => f.Sira).ThenBy(f => f.Id).ToList();
        _fotoSira = Math.Clamp(_fotoSira, 0, Math.Max(0, _fotolar.Count - 1));
        _ = FotoGosterAsync();

        var aktif = i.Durum == IlanDurumu.Aktif;
        _randevu.Enabled = aktif;
        _randevu.ToolTip = aktif ? "" : "Yalnızca aktif ilanlara randevu verilebilir.";
    }

    private void FotoGit(int yon)
    {
        if (_fotolar.Count < 2) return;
        _fotoSira = (_fotoSira + yon + _fotolar.Count) % _fotolar.Count;
        _ = FotoGosterAsync();
    }

    private void FotoTemizle()
    {
        var eski = _foto.Image;
        _foto.Image = null;
        eski?.Dispose();
    }

    /// <summary>Sıradaki fotoğrafı arka planda indirip açar; bu sırada pencere kullanılabilir kalır.</summary>
    private async Task FotoGosterAsync()
    {
        var istek = ++_fotoIstegi;
        FotoTemizle();

        var cok = _fotolar.Count > 1;
        _onceki.Visible = _sonraki.Visible = cok;
        if (_fotolar.Count == 0)
        {
            _fotoSayaci.Text = "Bu ilanın fotoğrafı yok. \"Fotoğraflar\" düğmesiyle ekleyebilirsiniz.";
            return;
        }
        var foto = _fotolar[_fotoSira];
        var sayac = $"{_fotoSira + 1} / {_fotolar.Count}";
        _fotoSayaci.Text = sayac + "   Fotoğraf yükleniyor…";

        Image? resim = null;
        try
        {
            // Sırası gelmeden geçilen fotoğraf boşuna indirilmez.
            resim = await Task.Run(() => istek == Volatile.Read(ref _fotoIstegi) ? Gorseller.Yukle(_baglam.Fotograflar.TamYol(foto)) : null);
        }
        catch (Exception) { /* indirilemedi: aşağıda "gösterilemiyor" yazılır */ }

        if (istek != _fotoIstegi || _kapandi || IsDisposed)
        {
            resim?.Dispose();
            return;
        }
        _foto.Image = resim;
        _fotoSayaci.Text = resim is null
            ? sayac + "  (bu fotoğraf gösterilemiyor)"
            : sayac + (cok ? "   (‹ › düğmeleri ya da klavyedeki ok tuşlarıyla gezinin)" : "");
    }

    // ---------------- Eylemler ----------------

    private async Task RandevuVerAsync()
    {
        if (_ilan is null) return;
        using var f = new RandevuEkleFormu(_baglam, new RandevuEklemeModeli { IlanId = _ilan.Id });
        if (f.ShowDialog(this) == DialogResult.OK)
            _baglam.Mesajlar.Bilgi("Randevu kaydedildi. Randevular sayfasında görebilirsiniz.");
        await Task.CompletedTask;
    }

    private async Task DuzenleAsync()
    {
        if (_ilan is null) return;
        using var f = new IlanDuzenleFormu(_baglam, IlanDuzenlemeModeli.Ilandan(_ilan));
        var kaydedildi = f.ShowDialog(this) == DialogResult.OK;
        if (kaydedildi || f.FotograflarDegisti)
        {
            Degisti = true;
            await YukleAsync();
        }
    }

    private async Task FotograflarAsync()
    {
        if (_ilan is null) return;
        using var f = new IlanFotograflariFormu(_baglam, _ilan.Id, _ilan.Baslik);
        f.ShowDialog(this);
        if (f.Degisti)
        {
            Degisti = true;
            _fotoSira = 0;
            await YukleAsync();
        }
    }

    /// <summary>Bir müşteri seçtirip bu ilan için portföy PDF'i üretir (Portföy PDF sayfasındaki servisin aynısı).</summary>
    private async Task PdfAsync()
    {
        if (_ilan is null) return;
        List<Musteri> musteriler;
        try { musteriler = await _baglam.Servisler.CalistirAsync((k, ct) => k.Musteriler.ListeleAsync(null, ct)); }
        catch (Exception e) { _baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); return; }
        if (musteriler.Count == 0) { _baglam.Mesajlar.Bilgi("PDF hazırlamak için önce bir müşteri kaydedin."); return; }

        var secim = new LookUpEdit();
        secim.Properties.DataSource = musteriler.Select(m => new Secenek<int>(m.AdSoyad, m.Id)).ToList();
        secim.Properties.DisplayMember = nameof(Secenek<int>.Etiket);
        secim.Properties.ValueMember = nameof(Secenek<int>.Deger);
        secim.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek<int>.Etiket), ""));
        secim.Properties.ShowHeader = false;
        secim.Properties.NullText = "Müşteri seçin…";
        var sonucDegeri = XtraInputBox.Show(new XtraInputBoxArgs
        {
            Owner = this,
            Caption = "Müşteri için PDF",
            Prompt = "Bu ilan hangi müşteri için PDF'e eklensin?",
            Editor = secim,
            DefaultResponse = null
        });
        if (sonucDegeri is not int musteriId) return;
        var musteriAdi = musteriler.First(m => m.Id == musteriId).AdSoyad;

        using var dlg = new SaveFileDialog
        {
            Title = "PDF'i kaydet",
            Filter = "PDF dosyası (*.pdf)|*.pdf",
            FileName = $"portfoy-{DosyaAdi(musteriAdi)}-{DateTime.Now:yyyyMMdd}.pdf",
            OverwritePrompt = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        UseWaitCursor = true;
        try
        {
            var dto = new PortfoyOlusturDto { MusteriId = musteriId, IlanIdleri = new List<int> { _ilan.Id } };
            var tercih = _baglam.Tercihler;
            var sonuc = await _baglam.Servisler.CalistirAsync((k, ct) => k.Portfoy.PdfOlusturAsync(dto, tercih.EmlakciAdi, tercih.GenelUrl, ct));
            await File.WriteAllBytesAsync(dlg.FileName, sonuc.Pdf);
            if (_baglam.Mesajlar.Onay($"PDF kaydedildi.{Environment.NewLine}Şimdi açılsın mı?", "PDF hazır"))
                UiYardimcisi.DosyaAc(dlg.FileName);
        }
        catch (DogrulamaHatasi e) { _baglam.Mesajlar.Uyari(HataCevirici.Cevir(e), "Geçersiz seçim"); }
        catch (Exception e) { _baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); }
        finally { UseWaitCursor = false; }
    }

    private static string DosyaAdi(string s)
    {
        var gecersiz = Path.GetInvalidFileNameChars();
        return new string(s.Select(c => gecersiz.Contains(c) || c == ' ' ? '-' : c).ToArray());
    }
}
