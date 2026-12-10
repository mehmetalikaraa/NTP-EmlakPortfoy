using Emlak.Desktop.Core.Services;
using System.Collections.ObjectModel;
using Emlak.Shared;

namespace Emlak.Desktop.Core.ViewModels;

public class EvSahipleriViewModel : SayfaViewModel
{
    private EvSahibiDto? _secili;
    private string _ad = "", _tel = "", _email = "", _not = "";

    public EvSahipleriViewModel(Baglam b) : base(b)
    {
        YeniCommand = new RelayCommand(Yeni);
        KaydetCommand = new AsyncCommand(KaydetAsync);
        SilCommand = new AsyncCommand(SilAsync, () => Secili is not null);
    }

    public override string Baslik => "Ev Sahipleri";
    public override string Simge => "\uE77B";
    public ObservableCollection<EvSahibiDto> EvSahipleri { get; } = new();

    public string AdSoyad { get => _ad; set => Ata(ref _ad, value); }
    public string Telefon { get => _tel; set => Ata(ref _tel, value); }
    public string Email { get => _email; set => Ata(ref _email, value); }
    public string Not { get => _not; set => Ata(ref _not, value); }
    public string FormBasligi => Secili is null ? "Yeni ev sahibi" : Secili.AdSoyad;

    public EvSahibiDto? Secili
    {
        get => _secili;
        set
        {
            if (!Ata(ref _secili, value)) return;
            if (value is not null) { AdSoyad = value.AdSoyad; Telefon = value.Telefon ?? ""; Email = value.Email ?? ""; Not = value.Not ?? ""; }
            OnPropertyChanged(nameof(FormBasligi));
            SilCommand.YenidenDegerlendir();
        }
    }

    public RelayCommand YeniCommand { get; }
    public AsyncCommand KaydetCommand { get; }
    public AsyncCommand SilCommand { get; }

    public override async Task YukleAsync() => await ListeleAsync(null);

    private async Task ListeleAsync(int? seciliId)
    {
        var onceki = seciliId ?? Secili?.Id;
        List<EvSahibiDto>? liste = null;
        if (!await Calistir(async () => liste = await Api.EvSahipleriAsync()) || liste is null) return;
        PanelViewModel.Doldur(EvSahipleri, liste);
        var s = onceki is null ? null : EvSahipleri.FirstOrDefault(x => x.Id == onceki);
        if (s is not null) { _secili = null; Secili = s; } else if (Secili is not null) Yeni();
    }

    private void Yeni()
    {
        _secili = null; OnPropertyChanged(nameof(Secili)); OnPropertyChanged(nameof(FormBasligi));
        AdSoyad = Telefon = Email = Not = "";
        SilCommand.YenidenDegerlendir();
    }

    private async Task KaydetAsync()
    {
        if (string.IsNullOrWhiteSpace(AdSoyad)) { Ui.Hata("Ad soyad gerekli."); return; }
        var yeni = Secili is null;
        var dto = new EvSahibiDto { Id = Secili?.Id ?? 0, AdSoyad = AdSoyad.Trim(), Telefon = Etiketler.Bos(Telefon), Email = Etiketler.Bos(Email), Not = Etiketler.Bos(Not) };
        EvSahibiDto? kayit = null;
        if (!await Calistir(async () => kayit = yeni ? await Api.EvSahibiEkleAsync(dto) : await Api.EvSahibiGuncelleAsync(dto.Id, dto)) || kayit is null) return;
        DurumMetni = yeni ? "Ev sahibi eklendi." : "Ev sahibi güncellendi.";
        await ListeleAsync(kayit.Id);
    }

    private async Task SilAsync()
    {
        var s = Secili; if (s is null) return;
        if (!Ui.Onayla($"'{s.AdSoyad}' kaydı silinecek. Emin misiniz?")) return;
        if (!await Calistir(() => Api.EvSahibiSilAsync(s.Id))) return;
        DurumMetni = "Ev sahibi silindi.";
        Yeni();
        await ListeleAsync(null);
    }
}
