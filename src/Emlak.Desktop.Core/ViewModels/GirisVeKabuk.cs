using System.Collections.ObjectModel;
using Emlak.Desktop.Core.Services;

namespace Emlak.Desktop.Core.ViewModels;

public class LoginViewModel : ViewModelBase
{
    private readonly Action _girisBasarili;
    private string _apiAdresi, _kullaniciAdi, _sifre = "";
    private string? _hata;

    public LoginViewModel(Baglam b, Action girisBasarili, string? bilgi = null) : base(b)
    {
        _girisBasarili = girisBasarili;
        _apiAdresi = b.Ayarlar.ApiAdresi;
        _kullaniciAdi = b.Ayarlar.SonKullanici ?? "";
        _hata = bilgi;
        GirisCommand = new AsyncCommand(GirisYapAsync);
    }

    public string ApiAdresi { get => _apiAdresi; set => Ata(ref _apiAdresi, value); }
    public string KullaniciAdi { get => _kullaniciAdi; set => Ata(ref _kullaniciAdi, value); }
    public string Sifre { get => _sifre; set => Ata(ref _sifre, value); }
    /// <summary>Giriş ekranında satır içi gösterilen hata (iletişim kutusu yerine).</summary>
    public string? HataMetni { get => _hata; private set => Ata(ref _hata, value); }
    public AsyncCommand GirisCommand { get; }

    public async Task GirisYapAsync()
    {
        HataMetni = null;
        var adres = AyarDeposu.AdresDuzelt(ApiAdresi);
        if (adres is null) { HataMetni = "API adresi geçersiz. Örnek: http://localhost:5080"; return; }
        if (string.IsNullOrWhiteSpace(KullaniciAdi) || string.IsNullOrEmpty(Sifre)) { HataMetni = "Kullanıcı adı ve şifre gerekli."; return; }
        try
        {
            Api.AdresAyarla(adres);
            await Api.GirisYapAsync(KullaniciAdi.Trim(), Sifre);
        }
        catch (ApiHatasi e) { HataMetni = e.Message; return; }
        B.Ayarlar.ApiAdresi = adres;
        B.Ayarlar.SonKullanici = KullaniciAdi.Trim();
        try { B.AyarDeposu.Kaydet(B.Ayarlar); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* ayar yazılamasa da giriş geçerli */ }
        Sifre = "";
        _girisBasarili();
    }
}

public class KabukViewModel : ViewModelBase
{
    private readonly Action _cikis;
    private SayfaViewModel? _secili;

    public KabukViewModel(Baglam b, Action cikis) : base(b)
    {
        _cikis = cikis;
        Sayfalar = new ObservableCollection<SayfaViewModel>
        {
            new PanelViewModel(b), new IlanlarViewModel(b), new MusterilerViewModel(b),
            new EvSahipleriViewModel(b), new RandevularViewModel(b), new AyarlarViewModel(b)
        };
        CikisCommand = new RelayCommand(() => { Api.CikisYap(); _cikis(); });
    }

    public ObservableCollection<SayfaViewModel> Sayfalar { get; }
    public string Kullanici => Api.AdSoyad ?? "";
    public RelayCommand CikisCommand { get; }

    public SayfaViewModel? Secili
    {
        get => _secili;
        set { if (Ata(ref _secili, value) && value is not null) _ = YukleGuvenliAsync(value); }
    }

    public async Task GitAsync(SayfaViewModel sayfa)
    {
        _secili = sayfa; OnPropertyChanged(nameof(Secili));
        await YukleGuvenliAsync(sayfa);
    }

    private async Task YukleGuvenliAsync(SayfaViewModel s)
    {
        try { await s.YukleAsync(); }
        catch (Exception e) { Ui.Hata("Sayfa yüklenemedi: " + e.Message); }
    }
}

/// <summary>Pencerenin kök ViewModel'i: giriş ekranı ile ana kabuk arasında geçiş yapar.</summary>
public class UygulamaViewModel : ObservableObject
{
    private readonly Baglam _b;
    private object? _aktif;

    public UygulamaViewModel(Baglam b)
    {
        _b = b;
        _b.OturumSonlandi += () => GirisGoster("Oturum süresi doldu, lütfen yeniden giriş yapın.");
        GirisGoster(null);
    }

    public object? Aktif { get => _aktif; private set => Ata(ref _aktif, value); }

    public void GirisGoster(string? bilgi) => Aktif = new LoginViewModel(_b, KabugaGec, bilgi);

    private void KabugaGec()
    {
        var kabuk = new KabukViewModel(_b, () => GirisGoster(null));
        Aktif = kabuk;
        _ = kabuk.GitAsync(kabuk.Sayfalar[0]);
    }
}
