using Emlak.Data.Services;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using Emlak.WinForms.Altyapi;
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
    private readonly AccordionControl _menu;
    private readonly PanelControl _icerik;
    private readonly Dictionary<string, Func<ModulKontrolu>> _ureticiler = new();
    private readonly Dictionary<string, ModulKontrolu> _moduller = new();
    private readonly Dictionary<string, AccordionControlElement> _menuOgeleri = new();
    private ModulKontrolu? _aktif;

    public AnaForm(UygulamaBaglami baglam)
    {
        _baglam = baglam ?? throw new ArgumentNullException(nameof(baglam));

        Text = "Emlak Portföy ve Randevu Yönetimi";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1360, 820);
        MinimumSize = new Size(1100, 680);
        KeyPreview = true;

        _icerik = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        _menu = new AccordionControl { Dock = DockStyle.Left, Width = 240, AllowItemSelection = true };

        ModulleriKaydet();
        MenuyuKur();
        var durum = DurumCubuguOlustur();

        // Dock sırası: Fill önce eklenir ve öne alınır; kenar bileşenler sonra.
        Controls.Add(_icerik);
        Controls.Add(_menu);
        Controls.Add(durum);
        _icerik.BringToFront();
    }

    private void ModulleriKaydet()
    {
        _ureticiler["panel"] = () => new PanelModulu(_baglam);
        _ureticiler["ilanlar"] = () => new IlanlarModulu(_baglam);
        _ureticiler["harita"] = () => new HaritaModulu(_baglam);
        _ureticiler["musteriler"] = () => new MusterilerModulu(_baglam);
        _ureticiler["evsahipleri"] = () => new EvSahipleriModulu(_baglam);
        _ureticiler["randevular"] = () => new RandevularModulu(_baglam);
        _ureticiler["portfoy"] = () => new PortfoyModulu(_baglam);
        _ureticiler["ai"] = () => new YapayZekaModulu(_baglam);
        _ureticiler["raporlar"] = () => new RaporlarModulu(_baglam);
        _ureticiler["ayarlar"] = () => new AyarlarModulu(_baglam);
    }

    private void MenuyuKur()
    {
        AccordionControlElement Grup(string metin, params (string Anahtar, string Metin)[] sayfalar)
        {
            var g = new AccordionControlElement(ElementStyle.Group) { Text = metin, Expanded = true };
            foreach (var (anahtar, ad) in sayfalar)
            {
                var oge = new AccordionControlElement(ElementStyle.Item) { Text = ad, Tag = anahtar };
                _menuOgeleri[anahtar] = oge;
                g.Elements.Add(oge);
            }
            return g;
        }

        _menu.Elements.Add(Grup("Genel", ("panel", "Panel")));
        _menu.Elements.Add(Grup("Kayıtlar",
            ("ilanlar", "İlanlar"), ("harita", "Harita"), ("musteriler", "Müşteriler"), ("evsahipleri", "Ev Sahipleri"), ("randevular", "Randevular")));
        _menu.Elements.Add(Grup("Araçlar",
            ("portfoy", "Portföy PDF"), ("ai", "Yapay Zeka Asistanı"), ("raporlar", "Raporlar")));
        _menu.Elements.Add(Grup("Sistem", ("ayarlar", "Ayarlar")));

        _menu.ElementClick += async (_, e) =>
        {
            if (e.Element?.Tag is string anahtar) await SayfayaGecAsync(anahtar);
        };
    }

    private PanelControl DurumCubuguOlustur()
    {
        var baglanti = new LabelControl { Text = "●  Bağlı: " + _baglam.BaglantiOzeti, Dock = DockStyle.Left, AutoSizeMode = LabelAutoSizeMode.Default };
        baglanti.Appearance.ForeColor = Color.FromArgb(21, 128, 61);

        var ai = new LabelControl { Text = _baglam.Ai.Etkin ? "Yapay zeka: etkin" : "Yapay zeka: kapalı (GEMINI_API_KEY tanımlı değil)", Dock = DockStyle.Right, AutoSizeMode = LabelAutoSizeMode.Default };
        if (!_baglam.Ai.Etkin) ai.ToolTip = _baglam.Ai.DurumMetni;

        var cubuk = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = new Padding(12, 6, 12, 4)
        };
        cubuk.Controls.Add(baglanti);
        cubuk.Controls.Add(ai);
        return cubuk;
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_menuOgeleri.TryGetValue("panel", out var ilk)) _menu.SelectedElement = ilk;
        await SayfayaGecAsync("panel");
        await GunlukOzetiGosterAsync();
    }

    /// <summary>Açılışta bugün onaylı randevu varsa kısa özet gösterir (bekleyen talep sayısı + bugünkü saatler).</summary>
    private async Task GunlukOzetiGosterAsync()
    {
        try
        {
            var randevular = await _baglam.Servisler.CalistirAsync((k, ct) => k.Randevular.ListeleAsync(null, null, ct));
            var satirlar = randevular.Select(r => new Emlak.WinForms.Core.Modeller.RandevuSatiri(r.ToDto())).ToList();
            var ozet = Emlak.WinForms.Core.Bicim.GunlukOzet.Olustur(satirlar, DateTime.Now);
            if (ozet is not null) _baglam.Mesajlar.Bilgi(ozet, "Bugünün randevu özeti");
        }
        catch
        {
            // Özet yardımcı bir bilgidir; alınamazsa uygulamanın açılışını engellemez.
        }
    }

    protected override async void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.F5 && _aktif is not null)
        {
            e.Handled = true;
            await _aktif.YenileAsync();
        }
    }

    private async Task SayfayaGecAsync(string anahtar)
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

            foreach (var diger in _moduller.Values)
                if (!ReferenceEquals(diger, modul)) diger.Visible = false;

            modul.Visible = true;
            modul.BringToFront();
            _aktif = modul;
            Text = $"{modul.Baslik} - Emlak Portföy ve Randevu Yönetimi";
            await modul.YenileAsync();
        }
        catch (Exception ex)
        {
            _baglam.Mesajlar.Hata(Emlak.WinForms.Core.Servisler.HataCevirici.Cevir(ex));
        }
    }
}
