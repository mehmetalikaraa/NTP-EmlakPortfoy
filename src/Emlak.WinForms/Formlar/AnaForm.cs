using Emlak.Data.Services;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Moduller;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>
/// Ana pencere: solda AccordionControl menü, ortada seçili modülün gösterildiği içerik alanı, altta durum çubuğu.
/// Modüller ilk kullanımda üretilir ve saklanır; her seçimde verileri yenilenir.
/// </summary>
public sealed class AnaForm : XtraForm
{
    private readonly UygulamaBaglami _baglam;
    private readonly Panel _menu;
    private readonly Panel _icerik;
    private readonly Dictionary<string, Func<ModulKontrolu>> _ureticiler = new();
    private readonly Dictionary<string, ModulKontrolu> _moduller = new();
    private readonly Dictionary<string, NavOgesi> _menuOgeleri = new();
    private ModulKontrolu? _aktif;
    private readonly BildirimTakibi _bildirimler = new();
    private readonly BildirimZili _zil = new();
    private readonly System.Windows.Forms.Timer _bildirimZamanlayici = new() { Interval = 5 * 60 * 1000 };

    public AnaForm(UygulamaBaglami baglam)
    {
        _baglam = baglam ?? throw new ArgumentNullException(nameof(baglam));

        Text = "Emlak Portföy ve Randevu Yönetimi";
        Icon = Tasarim.UygulamaSimgesi();
        StartPosition = FormStartPosition.CenterScreen;
        // Büyük ölçekte (%150) istenen boyut ekrana sığmayabilir; çalışma alanıyla sınırlanır.
        var alan = Screen.PrimaryScreen?.WorkingArea.Size ?? new Size(1360, 820);
        MinimumSize = Sigdir(Tasarim.Olcek(new Size(1100, 680)), alan);
        Size = Sigdir(Tasarim.Olcek(new Size(1376, 860)), alan);
        KeyPreview = true;

        _icerik = new Panel { Dock = DockStyle.Fill, BackColor = Tasarim.Zemin };
        _menu = new Panel { Dock = DockStyle.Left, Width = Tasarim.Olcek(252), BackColor = Tasarim.MenuZemin };

        ModulleriKaydet();
        MenuyuKur();
        var durum = DurumCubuguOlustur();
        var ust = UstCubukOlustur();
        // Tab sırası: menü, zil, sayfa.
        _menu.TabIndex = 0;
        ust.TabIndex = 1;
        _icerik.TabIndex = 2;

        // Dock sırası (sondan başa işlenir): menü tam boy solda, durum çubuğu içeriğin altında, içerik kalanı doldurur.
        Controls.Add(_icerik);
        Controls.Add(ust);
        Controls.Add(durum);
        Controls.Add(_menu);
        _icerik.BringToFront();
    }

    private static Size Sigdir(Size istenen, Size alan) => new(Math.Min(istenen.Width, alan.Width), Math.Min(istenen.Height, alan.Height));

    private void ModulleriKaydet()
    {
        _ureticiler["panel"] = () => new PanelModulu(_baglam, HedefeGitAsync);
        _ureticiler["ilanlar"] = () => new IlanlarModulu(_baglam);
        _ureticiler["harita"] = () => new HaritaModulu(_baglam);
        _ureticiler["musteriler"] = () => new MusterilerModulu(_baglam);
        _ureticiler["randevular"] = () => new RandevularModulu(_baglam);
        _ureticiler["takvim"] = () => new TakvimModulu(_baglam);
        _ureticiler["portfoy"] = () => new PortfoyModulu(_baglam);
        _ureticiler["ai"] = () => new YapayZekaModulu(_baglam);
        _ureticiler["raporlar"] = () => new RaporlarModulu(_baglam);
        _ureticiler["kazanc"] = () => new KazancModulu(_baglam);
        _ureticiler["ayarlar"] = () => new AyarlarModulu(_baglam);
    }

    private void MenuyuKur()
    {
        // Dock=Top ile eklenenler son eklenen en üstte durur; bu yüzden aşağıdan yukarıya doğru eklenir.
        var satirlar = new List<Control>();

        void Etiket(string metin)
        {
            var e = new Label
            {
                Text = metin.ToUpper(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")),
                Height = Tasarim.Olcek(32),
                Padding = Tasarim.Olcek(new Padding(26, 10, 0, 0)),
                ForeColor = Tasarim.MenuSoluk,
                BackColor = Tasarim.MenuZemin,
                Font = Tasarim.Font(8.25f, FontStyle.Bold)
            };
            satirlar.Add(e);
        }

        void Oge(string anahtar, string metin, string glif)
        {
            var oge = new NavOgesi(anahtar, metin, glif);
            oge.Click += async (_, _) => await SayfayaGecAsync(anahtar);
            _menuOgeleri[anahtar] = oge;
            satirlar.Add(oge);
        }

        Etiket("Genel");
        Oge("panel", "Panel", Tasarim.IkPanel);
        Etiket("Kayıtlar");
        Oge("ilanlar", "İlanlarım", Tasarim.IkEv);
        Oge("harita", "Harita", Tasarim.IkHarita);
        Oge("musteriler", "Müşteriler", Tasarim.IkKisiler);
        Oge("randevular", "Randevular", Tasarim.IkTakvim);
        Oge("takvim", "Takvim", Tasarim.IkSaat);
        Oge("kazanc", "Kazanç", "\uE8C7");
        Etiket("Araçlar");
        Oge("portfoy", "Portföy PDF", Tasarim.IkBelge);
        Oge("ai", "Yapay Zeka Asistanı", Tasarim.IkSohbet);
        Oge("raporlar", "Raporlar", Tasarim.IkGrafik);
        Etiket("Sistem");
        Oge("ayarlar", "Ayarlar", Tasarim.IkAyar);

        // Çok kısa pencerede menü kayar; en alttaki öğe kesilmez.
        var ogeler = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Tasarim.MenuZemin };
        for (int i = satirlar.Count - 1; i >= 0; i--)
        {
            satirlar[i].Dock = DockStyle.Top;
            satirlar[i].TabIndex = i;
            ogeler.Controls.Add(satirlar[i]);
        }
        _menu.Controls.Add(ogeler);

        // Marka alanı (en üst) ve emlakçı kartı (en alt)
        var marka = new Panel { Dock = DockStyle.Top, Height = Tasarim.Olcek(88), BackColor = Tasarim.MenuZemin };
        marka.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var logo = Tasarim.Olcek(new Rectangle(24, 24, 42, 42));
            using (var yol = Tasarim.Yuvarlak(logo, Tasarim.Olcek(12f)))
            using (var f = new System.Drawing.Drawing2D.LinearGradientBrush(logo, Tasarim.BirincilParlak, Tasarim.Birincil, 60f))
                g.FillPath(f, yol);
            Tasarim.IkonCiz(g, Tasarim.IkEv, logo, Color.White, Tasarim.Olcek(22f));
            TextRenderer.DrawText(g, "Emlak Portföy", Tasarim.Font(13.5f, FontStyle.Bold), Tasarim.Olcek(new Rectangle(78, 24, 170, 24)), Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "Randevu Yönetimi", Tasarim.Font(9f), Tasarim.Olcek(new Rectangle(78, 47, 170, 20)), Tasarim.MenuSoluk, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        };
        _menu.Controls.Add(marka);

        var kullanici = new Panel { Dock = DockStyle.Bottom, Height = Tasarim.Olcek(72), BackColor = Tasarim.MenuZemin };
        var avatar = new Avatar(_baglam.Emlakci.AdSoyad) { Location = new Point(Tasarim.Olcek(22), Tasarim.Olcek(17)) };
        var ad = new Label
        {
            Text = _baglam.Emlakci.AdSoyad,
            Bounds = Tasarim.Olcek(new Rectangle(70, 16, 165, 22)),
            ForeColor = Color.White,
            BackColor = Tasarim.MenuZemin,
            Font = Tasarim.Yari(10f),
            AutoEllipsis = true
        };
        var rol = new Label { Text = "Emlak danışmanı", Bounds = Tasarim.Olcek(new Rectangle(70, 38, 165, 18)), ForeColor = Tasarim.MenuSoluk, BackColor = Tasarim.MenuZemin, Font = Tasarim.Font(8.75f) };
        kullanici.Controls.Add(avatar);
        kullanici.Controls.Add(ad);
        kullanici.Controls.Add(rol);
        kullanici.Paint += (_, e) =>
        {
            using var k = new Pen(Tasarim.MenuCizgi);
            e.Graphics.DrawLine(k, Tasarim.Olcek(20), 0, kullanici.Width - Tasarim.Olcek(20), 0);
        };
        _menu.Controls.Add(kullanici);
    }

    /// <summary>İçerik alanının üstündeki ince çubuk: sağ üstte bildirim zili.</summary>
    private Panel UstCubukOlustur()
    {
        var cubuk = new Panel { Dock = DockStyle.Top, Height = Tasarim.Olcek(58), BackColor = Tasarim.Zemin, Padding = Tasarim.Olcek(new Padding(0, 8, 24, 4)) };
        _zil.Dock = DockStyle.Right;
        _zil.Click += (_, _) => BildirimListesiniAc();
        cubuk.Controls.Add(_zil);

        _bildirimZamanlayici.Tick += async (_, _) => await BildirimleriYenileAsync();
        _bildirimZamanlayici.Start();
        return cubuk;
    }

    private void BildirimListesiniAc()
    {
        var panel = new BildirimListesiPaneli(_bildirimler.Bildirimler, _bildirimler.Okunmamis);
        var acilir = new ToolStripDropDown { AutoClose = true, Padding = Padding.Empty, Margin = Padding.Empty, DropShadowEnabled = true };
        acilir.Items.Add(new ToolStripControlHost(panel) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = panel.Size });
        // Kapatma ve sayfa değişimi, tıklanan satırın kendi olayı bittikten sonra çalışır (satır olayının içinde yok edilmez).
        panel.Secildi += b => BeginInvoke(async () =>
        {
            acilir.Close();
            await HedefeGitAsync(b.Hedef);
        });
        acilir.Closed += (_, _) => { if (IsHandleCreated) BeginInvoke(acilir.Dispose); };
        acilir.Show(_zil, new Point(_zil.Width - panel.Width, _zil.Height + Tasarim.Olcek(4)));
        panel.IlkSatiraOdaklan();

        // Liste açıldı: bildirimler görüldü sayılır, rozet söner (satırlardaki "yeni" şeridi bu açılışta görünür kalır).
        _bildirimler.HepsiniOkunduYap();
        _zil.Sayi = _bildirimler.OkunmamisSayisi;
    }

    /// <summary>Bildirimleri yeniden hesaplar: bugünkü randevular, bekleyen talepler, ilgi gören ama randevusu olmayan ilanlar.</summary>
    private async Task BildirimleriYenileAsync()
    {
        try
        {
            var randevular = await _baglam.Servisler.CalistirAsync((k, ct) => k.Randevular.ListeleAsync(null, null, ct));
            var panel = await _baglam.Servisler.CalistirAsync((k, ct) => k.Panel.GetirAsync(ct));
            var aramalar = await _baglam.Servisler.CalistirAsync((k, ct) => k.Gorusmeler.BekleyenAramalarAsync(ct));
            var satirlar = randevular.Select(r => new RandevuSatiri(r.ToDto())).ToList();
            _bildirimler.Guncelle(BildirimOlusturucu.Olustur(satirlar, panel.IlanBasinaIlgi, DateTime.Now, aramalar.Select(g => g.ToDto())));
            _zil.Sayi = _bildirimler.OkunmamisSayisi;
        }
        catch
        {
            // Bildirimler yardımcı bilgidir; alınamazsa uygulamanın çalışmasını engellemez.
        }
    }

    private Panel DurumCubuguOlustur()
    {
        var baglanti = new Label
        {
            Text = "●  Bağlı: " + _baglam.BaglantiOzeti + "   ·   Emlakçı: " + _baglam.Emlakci.AdSoyad,
            Dock = DockStyle.Left,
            AutoSize = true,
            Padding = Tasarim.Olcek(new Padding(0, 0, 4, 0)),
            ForeColor = Tasarim.Yesil,
            Font = Tasarim.Font(9f),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent
        };

        var ai = new Label
        {
            Text = _baglam.Ai.Etkin ? "Yapay zeka: etkin" : "Yapay zeka: kapalı (GEMINI_API_KEY tanımlı değil)",
            Dock = DockStyle.Right,
            AutoSize = true,
            Padding = Tasarim.Olcek(new Padding(0, 0, 4, 0)),
            ForeColor = _baglam.Ai.Etkin ? Tasarim.Birincil : Tasarim.YaziSoluk,
            Font = Tasarim.Font(9f),
            TextAlign = ContentAlignment.MiddleRight,
            BackColor = Color.Transparent
        };
        if (!_baglam.Ai.Etkin) new ToolTip().SetToolTip(ai, _baglam.Ai.DurumMetni);

        var cubuk = new Panel { Dock = DockStyle.Bottom, Height = Tasarim.Olcek(32), BackColor = Color.White, Padding = Tasarim.Olcek(new Padding(24, 8, 24, 0)) };
        cubuk.Paint += (_, e) =>
        {
            using var k = new Pen(Tasarim.Kenar);
            e.Graphics.DrawLine(k, 0, 0, cubuk.Width, 0);
        };
        cubuk.Controls.Add(baglanti);
        cubuk.Controls.Add(ai);
        return cubuk;
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await SayfayaGecAsync("panel");
        await BildirimleriYenileAsync();
        if (EkranGoruntusu.Klasor is not null) { await EkranTurunuYapAsync(); return; }
    }

    private async Task EkranTurunuYapAsync()
    {
        foreach (var anahtar in _ureticiler.Keys.ToList())
        {
            await SayfayaGecAsync(anahtar);
            await Task.Delay(3500);
            Application.DoEvents();
            EkranGoruntusu.Kaydet(this, anahtar);
        }
        Close();
    }

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.F5 && _aktif is not null)
        {
            e.Handled = true;
            await _aktif.YenileAsync();
            await BildirimleriYenileAsync();
        }
    }

    /// <summary>
    /// Bildirim, özet kartı ya da panel satırının gösterdiği yere gider: önce sayfa açılıp verisi yenilenir,
    /// sonra (kayıt verildiyse) o kayıt seçilir ya da ayrıntısı açılır.
    /// </summary>
    private async Task HedefeGitAsync(KayitHedefi hedef)
    {
        var randevuMu = hedef.Sayfa is HedefSayfa.BekleyenRandevular or HedefSayfa.OnayliRandevular;
        // Randevular sayfası RandevuyaGitAsync içinde kendisi yenilenir; burada ikinci kez yüklenmez.
        await SayfayaGecAsync(hedef.Sayfa switch
        {
            HedefSayfa.Ilanlar => "ilanlar",
            HedefSayfa.Musteriler => "musteriler",
            _ => "randevular"
        }, yenile: !randevuMu);
        try
        {
            // Yükleme sürerken kullanıcı başka sayfaya geçtiyse _aktif değişmiştir; hedef uygulanmaz.
            if (randevuMu && _aktif is RandevularModulu randevular)
                await randevular.RandevuyaGitAsync(hedef.KayitId, onayli: hedef.Sayfa == HedefSayfa.OnayliRandevular);
            else if (hedef is { Sayfa: HedefSayfa.Ilanlar, KayitId: { } ilanId } && _aktif is IlanlarModulu ilanlar)
                await ilanlar.IlanaGitAsync(ilanId);
            else if (hedef is { Sayfa: HedefSayfa.Musteriler, KayitId: { } musteriId } && _aktif is MusterilerModulu musteriler)
                musteriler.MusteriyeGit(musteriId);
        }
        catch (Exception ex)
        {
            _baglam.Mesajlar.Hata(Emlak.WinForms.Core.Servisler.HataCevirici.Cevir(ex));
        }
    }

    private async Task SayfayaGecAsync(string anahtar, bool yenile = true)
    {
        try
        {
            if (!_moduller.TryGetValue(anahtar, out var modul))
            {
                modul = _ureticiler[anahtar]();
                modul.Visible = false;
                _moduller[anahtar] = modul;
                _icerik.Controls.Add(modul);
            }

            foreach (var (k, oge) in _menuOgeleri) oge.Secili = k == anahtar;
            foreach (var diger in _moduller.Values)
                if (!ReferenceEquals(diger, modul)) diger.Visible = false;

            modul.Visible = true;
            modul.BringToFront();
            _aktif = modul;
            Text = $"{modul.Baslik} - Emlak Portföy ve Randevu Yönetimi";
            if (yenile) await modul.YenileAsync();
        }
        catch (Exception ex)
        {
            _baglam.Mesajlar.Hata(Emlak.WinForms.Core.Servisler.HataCevirici.Cevir(ex));
        }
    }
}
