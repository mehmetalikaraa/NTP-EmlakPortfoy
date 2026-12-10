using System.Collections.ObjectModel;
using Emlak.Desktop.Core.Services;
using Emlak.Shared;

namespace Emlak.Desktop.Core.ViewModels;

public class SaatSatiri : ObservableObject
{
    private int _gun; private string _bas = "09:00", _bit = "18:00";
    public int Gun { get => _gun; set => Ata(ref _gun, value); }
    public string Baslangic { get => _bas; set => Ata(ref _bas, value); }
    public string Bitis { get => _bit; set => Ata(ref _bit, value); }
}

public class AyarlarViewModel : SayfaViewModel
{
    private string _adres;

    public AyarlarViewModel(Baglam b) : base(b)
    {
        _adres = b.Ayarlar.ApiAdresi;
        AdresiKaydetCommand = new RelayCommand(AdresiKaydet);
        SatirEkleCommand = new RelayCommand(() => Saatler.Add(new SaatSatiri { Gun = 1 }));
        SatirSilCommand = new RelayCommand(() => { if (SeciliSatir is not null) Saatler.Remove(SeciliSatir); });
        SaatleriKaydetCommand = new AsyncCommand(SaatleriKaydetAsync);
    }

    public override string Baslik => "Ayarlar";
    public override string Simge => "\uE713";
    public List<Secenek<int>> Gunler { get; } = Etiketler.Gunler();
    public ObservableCollection<SaatSatiri> Saatler { get; } = new();
    public SaatSatiri? SeciliSatir { get; set; }
    public string ApiAdresi { get => _adres; set => Ata(ref _adres, value); }
    public string AyarDosyasi => B.AyarDeposu.DosyaYolu;

    public RelayCommand AdresiKaydetCommand { get; }
    public RelayCommand SatirEkleCommand { get; }
    public RelayCommand SatirSilCommand { get; }
    public AsyncCommand SaatleriKaydetCommand { get; }

    public override async Task YukleAsync()
    {
        List<MusaitSaatDto>? liste = null;
        if (!await Calistir(async () => liste = await Api.MusaitSaatlerAsync()) || liste is null) return;
        PanelViewModel.Doldur(Saatler, liste
            .OrderBy(s => s.GunHaftasi == 0 ? 7 : s.GunHaftasi).ThenBy(s => s.Baslangic)
            .Select(s => new SaatSatiri { Gun = s.GunHaftasi, Baslangic = s.Baslangic.ToString("HH:mm"), Bitis = s.Bitis.ToString("HH:mm") }));
    }

    private void AdresiKaydet()
    {
        var adres = AyarDeposu.AdresDuzelt(ApiAdresi);
        if (adres is null) { Ui.Hata("API adresi geçersiz. Örnek: http://localhost:5080"); return; }
        try
        {
            B.Ayarlar.ApiAdresi = adres;
            B.AyarDeposu.Kaydet(B.Ayarlar);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { Ui.Hata("Ayar dosyası yazılamadı: " + e.Message); return; }
        Api.AdresAyarla(adres);
        ApiAdresi = adres;
        DurumMetni = "API adresi kaydedildi. Gerekirse çıkış yapıp yeniden giriş yapın.";
    }

    /// <summary>Satırları doğrular ve API modeline çevirir.</summary>
    public List<MusaitSaatDto> SaatleriDogrula()
    {
        var sonuc = new List<MusaitSaatDto>();
        foreach (var s in Saatler)
        {
            var gun = Etiketler.GunAdlari[s.Gun];
            var bas = Etiketler.Saat(s.Baslangic, $"{gun} başlangıç saati");
            var bit = Etiketler.Saat(s.Bitis, $"{gun} bitiş saati");
            if (bit <= bas) throw new FormHatasi($"{gun}: bitiş saati başlangıçtan sonra olmalı.");
            sonuc.Add(new MusaitSaatDto(s.Gun, bas, bit));
        }
        foreach (var g in sonuc.GroupBy(x => x.GunHaftasi))
        {
            var sirali = g.OrderBy(x => x.Baslangic).ToList();
            for (int i = 1; i < sirali.Count; i++)
                if (sirali[i].Baslangic < sirali[i - 1].Bitis) throw new FormHatasi($"{Etiketler.GunAdlari[g.Key]}: çalışma saatleri çakışıyor.");
        }
        return sonuc;
    }

    private async Task SaatleriKaydetAsync()
    {
        List<MusaitSaatDto> liste;
        try { liste = SaatleriDogrula(); }
        catch (FormHatasi e) { Ui.Hata(e.Message); return; }
        if (!await Calistir(() => Api.MusaitSaatleriKaydetAsync(liste))) return;
        DurumMetni = "Çalışma saatleri kaydedildi.";
    }
}
