using Emlak.Desktop.Core.ViewModels;

namespace Emlak.Desktop.Core.Services;

/// <summary>Pencere/iletişim kutusu işleri. WPF tarafı uygular; testlerde sahtesi kullanılır.</summary>
public interface IKullaniciEtkilesimi
{
    void Bilgi(string mesaj);
    void Hata(string mesaj);
    bool Onayla(string soru);
    /// <summary>Kaydet iletişim kutusu; iptalde null.</summary>
    string? PdfKaydetYoluSec(string onerilenAd);
    /// <summary>Fotoğraf seçme iletişim kutusu (çoklu); iptalde boş.</summary>
    IReadOnlyList<string> FotografSec();
    void PanoyaKopyala(string metin);
    void DosyaAc(string yol);
    void YeniIlanEslesmeleriniGoster(YeniIlanEslesmeViewModel vm);
}

public interface IDosyaServisi
{
    byte[] OkuBayt(string yol);
    void YazBayt(string yol, byte[] icerik);
}

public class DosyaServisi : IDosyaServisi
{
    public byte[] OkuBayt(string yol) => File.ReadAllBytes(yol);
    public void YazBayt(string yol, byte[] icerik) => File.WriteAllBytes(yol, icerik);
}

/// <summary>Tüm ViewModel'lerin paylaştığı servisler.</summary>
public class Baglam
{
    public Baglam(IApiIstemci api, IKullaniciEtkilesimi ui, IDosyaServisi dosya, AyarDeposu ayarDeposu)
    {
        Api = api; Ui = ui; Dosya = dosya; AyarDeposu = ayarDeposu;
        Ayarlar = ayarDeposu.Yukle();
    }

    public IApiIstemci Api { get; }
    public IKullaniciEtkilesimi Ui { get; }
    public IDosyaServisi Dosya { get; }
    public AyarDeposu AyarDeposu { get; }
    public UygulamaAyarlari Ayarlar { get; }

    /// <summary>API 401 döndürdüğünde (oturum süresi doldu) tetiklenir.</summary>
    public event Action? OturumSonlandi;
    internal void OturumSonlandiBildir() => OturumSonlandi?.Invoke();
}
