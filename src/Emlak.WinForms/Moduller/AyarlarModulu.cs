using DevExpress.Skins;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Ayarlar;
using Emlak.WinForms.Core.Servisler;
using Emlak.WinForms.Formlar;

namespace Emlak.WinForms.Moduller;

/// <summary>Ayarlar: bağlantı bilgileri, görünüm (skin), emlakçı adı ve ilan sayfası adresi, yapay zeka durumu.</summary>
public sealed class AyarlarModulu : ModulKontrolu
{
    private readonly ComboBoxEdit _tema = new();
    private readonly TextEdit _emlakci = new();
    private readonly TextEdit _genelUrl = new();

    public AyarlarModulu(UygulamaBaglami baglam) : base(baglam, "Ayarlar")
    {
        var yerlesim = new LayoutControl { Dock = DockStyle.Fill };
        yerlesim.BeginUpdate();
        yerlesim.BackColor = Color.White;
        yerlesim.Appearance.Control.BackColor = Color.White;
        yerlesim.Appearance.Control.Options.UseBackColor = true;

        var baglanti = new LabelControl { Text = $"Bağlı veritabanı: {baglam.BaglantiOzeti}", AutoSizeMode = LabelAutoSizeMode.Vertical };
        yerlesim.AddItem("", baglanti).TextVisible = false;
        var degistir = UiYardimcisi.Dugme("Bağlantı ayarlarını değiştir…", BaglantiyiDegistirAsync, 230);
        yerlesim.AddItem("", degistir).TextVisible = false;
        var not = new LabelControl
        {
            Text = "EMLAK_DB ortam değişkeni tanımlıysa her açılışta o kullanılır ve buradaki değişiklik etkisiz kalır.",
            AutoSizeMode = LabelAutoSizeMode.Vertical
        };
        yerlesim.AddItem("", not).TextVisible = false;

        _tema.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        foreach (SkinContainer s in SkinManager.Default.Skins)
            _tema.Properties.Items.Add(s.SkinName);
        _tema.EditValue = baglam.Tercihler.Tema;
        _tema.SelectedIndexChanged += (_, _) =>
        {
            if (_tema.EditValue is string ad) Program.TemaUygula(ad);
        };
        yerlesim.AddItem("Görünüm teması", _tema);

        _emlakci.Text = baglam.Tercihler.EmlakciAdi;
        yerlesim.AddItem("Emlakçı adı (PDF kapağı)", _emlakci);
        _genelUrl.Text = baglam.Tercihler.GenelUrl;
        yerlesim.AddItem("İlan sayfası adresi", _genelUrl);
        yerlesim.AddItem("", UiYardimcisi.Dugme("Tercihleri kaydet", KaydetAsync, 190, birincil: true)).TextVisible = false;

        var ai = new LabelControl { Text = "Yapay zeka: " + baglam.Ai.DurumMetni, AutoSizeMode = LabelAutoSizeMode.Vertical };
        yerlesim.AddItem("", ai).TextVisible = false;
        var klasor = new LabelControl
        {
            Text = "Fotoğraf klasörü: " + IlanFotografDeposu.VarsayilanKlasor() + "  (değiştirmek için EMLAK_YUKLEME ortam değişkenini kullanın)",
            AutoSizeMode = LabelAutoSizeMode.Vertical
        };
        yerlesim.AddItem("", klasor).TextVisible = false;
        yerlesim.EndUpdate();

        var kart = new KartPaneli("Tercihler", 10) { Dock = DockStyle.Left, Width = 820 };
        kart.Controls.Add(yerlesim);
        IcerikAlani.Controls.Add(kart);
    }

    protected override Task VeriYukleAsync() => Task.CompletedTask;

    private Task KaydetAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_emlakci.Text))
            {
                Mesajlar.Uyari("Emlakçı adı boş olamaz.");
                return Task.CompletedTask;
            }
            if (!Uri.TryCreate(_genelUrl.Text.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                Mesajlar.Uyari("İlan sayfası adresi http:// veya https:// ile başlayan geçerli bir adres olmalı.");
                return Task.CompletedTask;
            }

            var t = Baglam.Tercihler;
            t.EmlakciAdi = _emlakci.Text.Trim();
            t.GenelUrl = _genelUrl.Text.Trim();
            if (_tema.EditValue is string ad) t.Tema = ad;
            Baglam.TercihDeposu.Kaydet(t);
            Mesajlar.Bilgi("Tercihler kaydedildi.");
        }
        catch (Exception e) { HataGoster(e); }
        return Task.CompletedTask;
    }

    private Task BaglantiyiDegistirAsync()
    {
        using var f = new BaglantiAyarlariForm(Baglam.BaglantiDeposu.Yukle(), "Yeni bağlantı bir sonraki açılışta kullanılır.");
        if (f.ShowDialog(FindForm()) != DialogResult.OK) return Task.CompletedTask;
        try
        {
            Baglam.BaglantiDeposu.Kaydet(f.Ayarlar, f.ParolayiKaydet);
            Mesajlar.Bilgi("Bağlantı ayarları kaydedildi. Değişikliğin geçerli olması için uygulamayı yeniden başlatın.");
        }
        catch (Exception e) { HataGoster(e); }
        return Task.CompletedTask;
    }
}
