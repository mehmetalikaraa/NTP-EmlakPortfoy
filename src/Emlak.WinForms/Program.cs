using System.IO;
using System.Globalization;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using Emlak.Data;
using Emlak.WinForms.Ai;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Ayarlar;
using Emlak.WinForms.Core.Servisler;
using Emlak.WinForms.Formlar;

namespace Emlak.WinForms;

internal static class Program
{
    private static readonly IKullaniciMesajlari Mesajlar = new XtraKullaniciMesajlari();

    [STAThread]
    private static void Main()
    {
        // DevExpress yüksek DPI desteği, görsel stiller ve yerel ayar uygulama başlamadan önce ayarlanır.
        WindowsFormsSettings.SetDPIAware();
        Tasarim.Baslat();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        TurkceKulturAyarla();

        KuresselHataYakalayicilariKur();

        var tercihDeposu = new TercihDeposu();
        var tercihler = tercihDeposu.Yukle();
        TemaUygula(tercihler.Tema);
        TurkceYerellestirme.Uygula();

        // Yayınlanan exe'nin içinde bulut.json varsa (bkz. yayinla.ps1) bulut veritabanına ve sitesine kendiliğinden bağlanılır.
        var bulut = BulutAyarlari.Yukle(typeof(Program).Assembly);
        if (!string.IsNullOrWhiteSpace(bulut?.SiteAdresi) && tercihler.GenelUrl == UygulamaTercihleri.VarsayilanGenelUrl)
            tercihler.GenelUrl = bulut.SiteAdresi.Trim().TrimEnd('/');
        IBaglantiAyarDeposu baglantiDeposu = new BaglantiAyarDeposu(gomuluBaglanti: () => string.IsNullOrWhiteSpace(bulut?.Veritabani) ? null : BaglantiDizesi.Duzelt(bulut.Veritabani));
        var yuklemeKlasoru = IlanFotografDeposu.VarsayilanKlasor();
        var baglanti = BaglantiKur(baglantiDeposu, yuklemeKlasoru, out var fabrika, out var ozet);
        if (baglanti is null || fabrika is null) return; // kullanıcı bağlantı penceresinden vazgeçti

        // Her emlakçı kendi hesabıyla girer; bundan sonra tüm servisler bu emlakçı adına çalışır.
        var emlakci = GirisYap(fabrika, tercihler, tercihDeposu);
        if (emlakci is null) return;

        var baglam = new UygulamaBaglami(fabrika, Mesajlar, AiEntegrasyonu.Olustur(), tercihler, tercihDeposu, baglantiDeposu, ozet, yuklemeKlasoru)
        {
            Emlakci = emlakci
        };
        // Eski sürümde yalnızca bu bilgisayarın diskine yazılmış fotoğraflar arka planda veritabanına (buluta) yüklenir.
        _ = Task.Run(async () =>
        {
            try
            {
                await using var db = fabrika.ContextFactory.CreateDbContext();
                await Emlak.Data.Services.FotografVerileri.EksikleriYukleAsync(db, baglam.Depolama);
            }
            catch (Exception) { /* bir sonraki açılışta yeniden denenir */ }
        });
        Application.Run(new AnaForm(baglam));
    }

    /// <summary>
    /// Kayıtlı/ortam bağlantısını dener; yoksa ya da başarısızsa bağlantı penceresini gösterir.
    /// Başarılı olunca şemayı hazırlar. Kullanıcı vazgeçerse null döner.
    /// </summary>
    private static string? BaglantiKur(IBaglantiAyarDeposu depo, string yuklemeKlasoru, out ServisFabrikasi? fabrika, out string ozet)
    {
        fabrika = null;
        ozet = "";
        var dize = depo.BaglantiDizesiniCoz();
        string? bilgi = dize is null ? "Veritabanı bağlantısı henüz tanımlı değil." : null;

        while (true)
        {
            if (dize is not null)
            {
                var hata = DeneVeHazirla(dize, yuklemeKlasoru, out fabrika);
                if (hata is null)
                {
                    var a = BaglantiAyarlari.DizedenOku(dize);
                    ozet = a is null ? "PostgreSQL" : $"{a.Sunucu}:{a.Port} / {a.Veritabani}";
                    return dize;
                }
                bilgi = hata;
            }

            var baslangic = BaglantiAyarlari.DizedenOku(dize) ?? depo.Yukle();
            using var form = new BaglantiAyarlariForm(baslangic, bilgi);
            if (form.ShowDialog() != DialogResult.OK) return null;
            depo.Kaydet(form.Ayarlar, form.ParolayiKaydet);
            // Ortam değişkeni (EMLAK_DB) tanımlıysa bu oturumda yine de kullanıcının girdiği ayar denenir;
            // sonraki açılışta EMLAK_DB öncelikli olur.
            dize = form.Ayarlar.BaglantiDizesiOlustur();
        }
    }

    /// <summary>Giriş/kayıt penceresini gösterir; başarılıysa fabrikayı o emlakçıya bağlar. Vazgeçilirse null.</summary>
    private static Emlak.Data.Models.Kullanici? GirisYap(ServisFabrikasi fabrika, UygulamaTercihleri tercihler, TercihDeposu tercihDeposu)
    {
        using var giris = new GirisFormu(fabrika, tercihler.SonKullaniciAdi);
        if (giris.ShowDialog() != DialogResult.OK || giris.Emlakci is not { } k) return null;
        fabrika.AktifEmlakciId = k.Id;
        // PDF portföylerde emlakçı adı olarak oturum açan emlakçı kullanılır.
        tercihler.EmlakciAdi = k.AdSoyad;
        tercihler.SonKullaniciAdi = k.KullaniciAdi;
        try { tercihDeposu.Kaydet(tercihler); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return k;
    }

    private static string? DeneVeHazirla(string dize, string yuklemeKlasoru, out ServisFabrikasi? fabrika)
    {
        fabrika = null;
        try
        {
            var ornek = string.Equals(Environment.GetEnvironmentVariable("EMLAK_ORNEK_VERI"), "1", StringComparison.Ordinal)
                || string.Equals(Environment.GetEnvironmentVariable("EMLAK_ORNEK_VERI"), "true", StringComparison.OrdinalIgnoreCase);
            // İş arka planda yürür, açılış ekranı bu iş parçacığında boyanır; ekran, burası dönmeden (yani bir pencere ya da mesaj açılmadan) kapanır.
            ServisFabrikasi? f = null;
            AcilisEkrani.Calistir("Veritabanına bağlanılıyor…", async () =>
            {
                f = new ServisFabrikasi(dize, yuklemeKlasoru);
                await VeritabaniBaglantisi.HazirlaAsync(f, ornek);
            });
            fabrika = f;
            return null;
        }
        catch (Exception e)
        {
            return HataCevirici.Cevir(e);
        }
    }

    private static void TurkceKulturAyarla()
    {
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = tr;
        Thread.CurrentThread.CurrentCulture = tr;
        Thread.CurrentThread.CurrentUICulture = tr;
    }

    internal static void TemaUygula(string tema)
    {
        try
        {
            UserLookAndFeel.Default.SetSkinStyle(string.IsNullOrWhiteSpace(tema) ? UygulamaTercihleri.VarsayilanTema : tema);
            if (string.IsNullOrWhiteSpace(tema) || tema == UygulamaTercihleri.VarsayilanTema) Tasarim.VurguRengiUygula();
        }
        catch (Exception)
        {
            // Skin bulunamazsa varsayılan görünümle devam edilir.
            try { UserLookAndFeel.Default.SetSkinStyle(UygulamaTercihleri.VarsayilanTema); } catch (Exception) { }
        }
    }

    private static void KuresselHataYakalayicilariKur()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => BeklenmeyenHata(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) BeklenmeyenHata(ex);
        };
        // Gözlenmeyen Task hataları sonlandırıcı iş parçacığında gelir; arayüz göstermeden yutulur (işlem sonucu zaten kullanıcıya iletilir).
        TaskScheduler.UnobservedTaskException += (_, e) => e.SetObserved();
    }

    private static void BeklenmeyenHata(Exception e)
    {
        try
        {
            var mesaj = HataCevirici.Cevir(e is AggregateException a && a.InnerException is not null ? a.InnerException : e);
            Mesajlar.Hata(mesaj + Environment.NewLine + Environment.NewLine +
                          "Sorun devam ederse uygulamayı yeniden başlatın.", "Beklenmeyen hata");
        }
        catch (Exception)
        {
            // Hata penceresi de açılamıyorsa yapılacak bir şey yok; uygulama çökmesin.
        }
    }
}
