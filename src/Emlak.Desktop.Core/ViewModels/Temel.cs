using System.Collections.ObjectModel;
using Emlak.Desktop.Core.Services;

namespace Emlak.Desktop.Core.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    protected readonly Baglam B;
    protected ViewModelBase(Baglam b) { B = b; }

    protected IApiIstemci Api => B.Api;
    protected IKullaniciEtkilesimi Ui => B.Ui;

    private bool _mesgul;
    public bool Mesgul { get => _mesgul; private set { if (Ata(ref _mesgul, value)) OnPropertyChanged(nameof(Bosta)); } }
    public bool Bosta => !Mesgul;

    private string? _durumMetni;
    /// <summary>Sayfa altındaki kısa durum/bilgi satırı.</summary>
    public string? DurumMetni { get => _durumMetni; set => Ata(ref _durumMetni, value); }

    /// <summary>İşi çalıştırır; hataları iletişim kutusuyla gösterir. Başarılıysa true döner.</summary>
    protected async Task<bool> Calistir(Func<Task> is_)
    {
        Mesgul = true;
        try { await is_(); return true; }
        catch (ApiHatasi e) when (e.Durum == System.Net.HttpStatusCode.Unauthorized && Api.GirisYapildi)
        {
            Api.CikisYap();
            Ui.Hata(e.Message);
            B.OturumSonlandiBildir();
            return false;
        }
        catch (ApiHatasi e) { Ui.Hata(e.Message); return false; }
        catch (FormHatasi e) { Ui.Hata(e.Message); return false; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { Ui.Hata("Dosya işlemi başarısız: " + e.Message); return false; }
        finally { Mesgul = false; }
    }
}

/// <summary>Sol menüden açılan sayfalar.</summary>
public abstract class SayfaViewModel : ViewModelBase
{
    protected SayfaViewModel(Baglam b) : base(b) { }
    public abstract string Baslik { get; }
    /// <summary>Kenar menüde gösterilen Segoe MDL2 Assets simge karakteri.</summary>
    public virtual string Simge => "\uE700";
    /// <summary>Sayfa her açıldığında verileri sunucudan tazeler.</summary>
    public abstract Task YukleAsync();
}
