using DevExpress.XtraEditors;
using DevExpress.XtraEditors.DXErrorProvider;
using DevExpress.XtraLayout;
using Emlak.Data;
using Emlak.Data.Hatalar;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// Ekle/düzenle pencerelerinin ortak soyut atası (kalıtım + generic).
/// Şablon yöntem deseni: türev yalnızca alanları kurar (<see cref="AlanlariOlustur"/>), değerleri taşır
/// (<see cref="ModeldenDoldur"/>, <see cref="ModeleAktar"/>) ve kaydı yapar (<see cref="KaydetAsync"/>);
/// doğrulama, hata gösterimi, düğmeler ve iptal/kaydet akışı burada ortaktır.
/// </summary>
/// <typeparam name="TModel">Ekran değerlerini tutan, doğrulanabilir model.</typeparam>
public abstract class KayitDuzenleFormu<TModel> : XtraForm where TModel : class, IDuzenlemeModeli
{
    private readonly SimpleButton _kaydet;
    private readonly SimpleButton _iptal;

    /// <summary>Alanlar doldurulduktan hemen sonraki değerler; yükleme başarısızsa null (kapanırken sorulmaz).</summary>
    private Dictionary<BaseEdit, string>? _ilkDegerler;
    private string _ilkEkDurum = "";
    private bool _kaydediliyor;

    protected KayitDuzenleFormu(UygulamaBaglami baglam, TModel model, string baslik)
    {
        Baglam = baglam ?? throw new ArgumentNullException(nameof(baglam));
        Model = model ?? throw new ArgumentNullException(nameof(model));

        Text = baslik;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = Tasarim.Olcek(new Size(640, 560));

        Yerlesim = new LayoutControl { Dock = DockStyle.Fill };
        Dogrulama = new DXValidationProvider { ValidationMode = ValidationMode.Manual };

        _kaydet = new SimpleButton { Text = "Kaydet", Size = Tasarim.Olcek(new Size(110, 36)), Margin = Tasarim.Olcek(new System.Windows.Forms.Padding(8, 0, 0, 0)) };
        _iptal = new SimpleButton { Text = "Vazgeç", Size = Tasarim.Olcek(new Size(110, 36)), Margin = Tasarim.Olcek(new System.Windows.Forms.Padding(8, 0, 0, 0)), DialogResult = DialogResult.Cancel };
        UiYardimcisi.DugmeStili(_kaydet, true);
        UiYardimcisi.DugmeStili(_iptal, false);
        _kaydet.Click += async (_, _) => await KaydetTiklandiAsync();

        var dugmeAkisi = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent };
        dugmeAkisi.Controls.Add(_iptal);
        dugmeAkisi.Controls.Add(_kaydet);
        var alt = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = Tasarim.Olcek(56),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = Tasarim.Olcek(new System.Windows.Forms.Padding(12, 10, 12, 10))
        };
        alt.Controls.Add(dugmeAkisi);

        Controls.Add(Yerlesim);
        Controls.Add(alt);
        Yerlesim.BringToFront();

        AcceptButton = _kaydet;
        CancelButton = _iptal;
    }

    protected UygulamaBaglami Baglam { get; }
    protected TModel Model { get; }
    protected LayoutControl Yerlesim { get; }
    protected DXValidationProvider Dogrulama { get; }

    /// <summary>Kaydet başarıyla tamamlandığında true.</summary>
    public bool Kaydedildi { get; private set; }

    // ---- Türevlerin doldurduğu adımlar ----

    /// <summary>Editörleri oluşturup <see cref="Yerlesim"/>'e ekler ve doğrulama kurallarını bağlar.</summary>
    protected abstract void AlanlariOlustur();

    /// <summary>Açılışta, editörler hazır olduktan sonra (varsa asenkron) açılır liste verilerini yükler.</summary>
    protected virtual Task HazirlikAsync() => Task.CompletedTask;

    protected abstract void ModeldenDoldur();

    /// <summary>Editör değerlerini modele yazar; geçersiz metin için FormHatasi fırlatabilir.</summary>
    protected abstract void ModeleAktar();

    /// <summary>Servis çağrısı (yeni kapsam içinde). Başarısızsa istisna fırlatır; form açık kalır.</summary>
    protected abstract Task KaydetAsync(TModel model, Emlak.Data.ServisKapsami kapsam, CancellationToken ct);

    /// <summary>Kayıttan sonra çalışır (ör. yeni ilan için eşleşen müşterileri gösterme).</summary>
    protected virtual Task KaydedildiktenSonraAsync() => Task.CompletedTask;

    /// <summary>Doğrulamadan sonra, kayıttan önce çalışır (ör. "yine de kaydedilsin mi?" sorusu). false dönerse kayıt yapılmaz, form açık kalır.</summary>
    protected virtual Task<bool> KayitOnayiAsync() => Task.FromResult(true);

    /// <summary>Editörlerin dışında tutulan değerlerin metni (ör. harita konumu); kaydedilmemiş değişiklik kontrolüne katılır.</summary>
    protected virtual string EkDurum() => "";

    // ---- Yardımcılar (türevler için) ----

    /// <summary>Yerleşime etiketli editör ekler.</summary>
    protected LayoutControlItem Ekle(string etiket, Control editor) => Yerlesim.AddItem(etiket, editor);

    protected static int? TamsayiOku(TextEdit kutu, string alan) => GirdiAyristirici.Tamsayi(kutu.Text, alan);

    protected static string? MetinOku(TextEdit kutu) => GirdiAyristirici.Bos(kutu.Text);

    // ---- Akış ----

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Yerlesim.BeginUpdate();
        try { AlanlariOlustur(); }
        finally { Yerlesim.EndUpdate(); }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Yerlesim.Enabled = false;
        try
        {
            await HazirlikAsync();
            if (IsDisposed) return; // yüklenirken pencere kapatıldı
            ModeldenDoldur();
            _ilkEkDurum = EkDurum();
            _ilkDegerler = Yerlesim.Controls.OfType<BaseEdit>().ToDictionary(k => k, DegerMetni);
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            Baglam.Mesajlar.Hata(HataCevirici.Cevir(ex));
        }
        finally
        {
            if (!IsDisposed) Yerlesim.Enabled = true;
        }
    }

    /// <summary>Karşılaştırma metni: 100 ile 100,00 ya da farklı satır sonları değişiklik sayılmaz.</summary>
    private static string DegerMetni(BaseEdit kutu) => kutu is SpinEdit sayi
        ? sayi.Value.ToString("G29")
        : (kutu.EditValue?.ToString() ?? "").Replace("\r\n", "\n");

    private bool DegisiklikVar() =>
        _ilkDegerler is not null && (_ilkEkDurum != EkDurum() || _ilkDegerler.Any(k => DegerMetni(k.Key) != k.Value));

    /// <summary>Esc, X ve Vazgeç: kaydedilmemiş değişiklik varsa sorar; kayıt sürerken pencere kapanmaz.</summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        // Uygulama ya da Windows kapanıyorsa engellenmez. (DialogResult ile kapanan pencerede neden None gelebilir.)
        if (e.Cancel || e.CloseReason is CloseReason.WindowsShutDown or CloseReason.ApplicationExitCall or CloseReason.TaskManagerClosing) return;
        if (_kaydediliyor) { e.Cancel = true; return; }
        if (Kaydedildi || !DegisiklikVar()) return;
        if (!Baglam.Mesajlar.Onay("Kaydedilmemiş değişiklikler var. Kaydetmeden kapatılsın mı?", "Kaydedilmemiş değişiklikler")) e.Cancel = true;
    }

    private async Task KaydetTiklandiAsync()
    {
        try
        {
            ModeleAktar();
        }
        catch (FormHatasi ex)
        {
            Baglam.Mesajlar.Uyari(ex.Message, "Geçersiz bilgi");
            return;
        }

        // 1) Editör kuralları (kırmızı uyarı simgeleri), 2) model doğrulaması (Türkçe mesaj listesi)
        if (!Dogrulama.Validate())
        {
            Baglam.Mesajlar.Uyari("Lütfen işaretli alanları düzeltin.", "Eksik bilgi");
            return;
        }
        var hatalar = Model.Dogrula();
        if (hatalar.Count > 0)
        {
            Baglam.Mesajlar.Uyari(string.Join(Environment.NewLine, hatalar.Select(h => "• " + h)), "Eksik veya geçersiz bilgi");
            return;
        }

        _kaydediliyor = true;
        _kaydet.Enabled = _iptal.Enabled = false;
        UseWaitCursor = true;
        try
        {
            if (!await KayitOnayiAsync()) return;
            await Baglam.Servisler.CalistirAsync((kapsam, ct) => KaydetAsync(Model, kapsam, ct));
            Kaydedildi = true;
            try { await KaydedildiktenSonraAsync(); }
            catch (Exception sonra)
            {
                // Kayıt başarılı; yalnızca yardımcı adım başarısız oldu. Pencere kapanır ki kayıt iki kez eklenmesin.
                Baglam.Mesajlar.Uyari("Kayıt yapıldı ancak sonraki adım tamamlanamadı: " + HataCevirici.Cevir(sonra));
            }
            _kaydediliyor = false; // kapanış artık engellenmesin
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (DogrulamaHatasi ex)
        {
            Baglam.Mesajlar.Uyari(HataCevirici.Cevir(ex), "Geçersiz bilgi");
        }
        catch (CakismaHatasi ex)
        {
            Baglam.Mesajlar.Uyari(HataCevirici.Cevir(ex), "Çakışma");
        }
        catch (Exception ex)
        {
            Baglam.Mesajlar.Hata(HataCevirici.Cevir(ex));
        }
        finally
        {
            _kaydediliyor = false;
            UseWaitCursor = false;
            if (!IsDisposed) _kaydet.Enabled = _iptal.Enabled = true;
        }
    }
}
