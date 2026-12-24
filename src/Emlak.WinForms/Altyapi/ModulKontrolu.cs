using DevExpress.XtraEditors;
using Padding = System.Windows.Forms.Padding;
using Emlak.Data.Hatalar;
using Emlak.WinForms.Core.Servisler;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// Tüm sayfaların soyut atası (kalıtım): başlık şeridi, yükleniyor göstergesi, ortak hata gösterimi ve
/// güvenli (try/catch'li) çalıştırma burada. Türevler yalnızca <see cref="IcerikAlani"/>'nı kurar ve
/// <see cref="VeriYukleAsync"/> metodunu doldurur.
/// </summary>
public abstract class ModulKontrolu : XtraUserControl, IModul
{
    private readonly LabelControl _baslikEtiketi;
    private readonly LabelControl _yukleniyorEtiketi;
    private int _yukleniyorSayaci;

    protected ModulKontrolu(UygulamaBaglami baglam, string baslik)
    {
        Baglam = baglam ?? throw new ArgumentNullException(nameof(baglam));
        Baslik = baslik;
        Dock = DockStyle.Fill;

        BackColor = Tasarim.Zemin;

        IcerikAlani = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = Tasarim.Olcek(new Padding(28, 4, 28, 24))
        };
        IcerikAlani.Appearance.BackColor = Tasarim.Zemin;
        IcerikAlani.Appearance.Options.UseBackColor = true;

        _baslikEtiketi = new LabelControl { Text = baslik, AutoSizeMode = LabelAutoSizeMode.None, Dock = DockStyle.Top, Height = Tasarim.Olcek(40) };
        _baslikEtiketi.Appearance.Font = Tasarim.Font(21f, FontStyle.Bold);
        _baslikEtiketi.Appearance.ForeColor = Tasarim.Yazi;
        _baslikEtiketi.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;

        var alt = new LabelControl { Text = AltBaslikBul(baslik), AutoSizeMode = LabelAutoSizeMode.None, Dock = DockStyle.Fill };
        alt.Appearance.Font = Tasarim.Font(10.25f);
        alt.Appearance.ForeColor = Tasarim.YaziSoluk;
        alt.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;

        _yukleniyorEtiketi = new LabelControl { Text = "Yükleniyor…", AutoSizeMode = LabelAutoSizeMode.None, Dock = DockStyle.Right, Width = Tasarim.Olcek(120), Visible = false };
        _yukleniyorEtiketi.Appearance.ForeColor = Tasarim.Birincil;
        _yukleniyorEtiketi.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        _yukleniyorEtiketi.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;

        var ust = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = Tasarim.Olcek(88),
            BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder,
            Padding = Tasarim.Olcek(new Padding(28, 22, 28, 4))
        };
        ust.Appearance.BackColor = Tasarim.Zemin;
        ust.Appearance.Options.UseBackColor = true;
        var metinler = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        metinler.Controls.Add(alt);
        metinler.Controls.Add(_baslikEtiketi);
        ust.Controls.Add(metinler);
        ust.Controls.Add(_yukleniyorEtiketi);
        metinler.BringToFront();

        // Dock sırası: önce Fill eklenir, sonra Top; Fill en öne alınır.
        Controls.Add(IcerikAlani);
        Controls.Add(ust);
        IcerikAlani.BringToFront();
    }

    private static string AltBaslikBul(string baslik) => baslik switch
    {
        "Panel" => "Portföyünüzün ve randevularınızın bugünkü özeti",
        "İlanlarım" => "Satılık ve kiralık ilanlarınızı fotoğraflarıyla görün, filtreleyin, yönetin",
        "Harita" => "İlanlarınızı Türkiye haritası üzerinde keşfedin",
        "Müşteriler" => "Müşteri kayıtları, arama kriterleri ve eşleşen ilanlar",
        "Randevular" => "Gösterim randevuları ve talepler",
        "Takvim" => "Ayrıntı için randevuya, yeni randevu için boş saate çift tıklayın",
        "Portföy PDF" => "Müşteriye özel ilan portföyü hazırlayın",
        "Yapay Zeka Asistanı" => "İlan metni ve müşteri eşleştirme önerileri",
        "Kazanç" => "Kapatılan satış ve kiralamalar, komisyon toplamları",
        "Raporlar" => "Yazdırılabilir ilan raporları",
        "Ayarlar" => "Görünüm, bağlantı ve tercihler",
        _ => ""
    };

    protected UygulamaBaglami Baglam { get; }
    protected IKullaniciMesajlari Mesajlar => Baglam.Mesajlar;

    /// <summary>Türevlerin kontrollerini eklediği alan.</summary>
    protected PanelControl IcerikAlani { get; }

    public string Baslik { get; }

    /// <summary>Verileri servislerden okuyup ekrana basar (türev doldurur). Hata yönetimi <see cref="YenileAsync"/>'tadır.</summary>
    protected abstract Task VeriYukleAsync();

    public async Task YenileAsync()
    {
        await GuvenliCalistirAsync(VeriYukleAsync);
    }

    /// <summary>
    /// Ortak try/catch: yükleniyor durumunu yönetir ve istisnaları anlamlı Türkçe mesaja çevirip gösterir.
    /// Doğrulama ve çakışma hataları "uyarı", diğerleri "hata" olarak sunulur. Başarılıysa true döner.
    /// </summary>
    protected async Task<bool> GuvenliCalistirAsync(Func<Task> islem)
    {
        YukleniyorDegistir(true);
        try
        {
            await islem();
            return true;
        }
        catch (DogrulamaHatasi e)
        {
            Mesajlar.Uyari(HataCevirici.Cevir(e), "Geçersiz bilgi");
        }
        catch (CakismaHatasi e)
        {
            Mesajlar.Uyari(HataCevirici.Cevir(e), "Çakışma");
        }
        catch (EmlakHatasi e)
        {
            // Kayıt bulunamadı, geçersiz işlem, yapay zeka anahtarı yok vb. beklenen iş kuralı durumları: uyarı olarak gösterilir.
            Mesajlar.Uyari(HataCevirici.Cevir(e));
        }
        catch (OperationCanceledException)
        {
            // kullanıcı iptal etti: sessiz geç
        }
        catch (Exception e)
        {
            HataGoster(e);
        }
        finally
        {
            YukleniyorDegistir(false);
        }
        return false;
    }

    /// <summary>Değer döndüren güvenli çağrı: hata olursa mesaj gösterir ve null döner (ör. düzenlenecek kaydı getirme).</summary>
    protected async Task<T?> GuvenliGetirAsync<T>(Func<Task<T>> islem) where T : class
    {
        T? sonuc = null;
        await GuvenliCalistirAsync(async () => sonuc = await islem());
        return sonuc;
    }

    protected void HataGoster(Exception e) => Mesajlar.Hata(HataCevirici.Cevir(e));

    private void YukleniyorDegistir(bool yukleniyor)
    {
        _yukleniyorSayaci = Math.Max(0, _yukleniyorSayaci + (yukleniyor ? 1 : -1));
        var aktif = _yukleniyorSayaci > 0;
        if (IsDisposed) return;
        _yukleniyorEtiketi.Visible = aktif;
        UseWaitCursor = aktif;
    }
}
