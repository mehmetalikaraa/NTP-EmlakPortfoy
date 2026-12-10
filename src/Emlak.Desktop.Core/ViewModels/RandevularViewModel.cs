using Emlak.Desktop.Core.Services;
using System.Collections.ObjectModel;
using Emlak.Shared;

namespace Emlak.Desktop.Core.ViewModels;

public class RandevularViewModel : SayfaViewModel
{
    private Secenek<RandevuDurumu?> _fDurum;
    private DateTime? _fTarih;
    private RandevuSatiri? _secili;
    private IlanSatiri? _yIlan;
    private MusteriSatiri? _yMusteri;
    private string _yAd = "", _yTel = "", _ySaat = "10:00", _yNot = "";
    private DateTime? _yTarih = DateTime.Today;

    public RandevularViewModel(Baglam b) : base(b)
    {
        DurumFiltreleri = Etiketler.RandevuDurumFiltreleri();
        _fDurum = DurumFiltreleri.First(d => d.Deger == RandevuDurumu.Bekliyor);
        FiltreleCommand = new AsyncCommand(ListeleAsync);
        TemizleCommand = new AsyncCommand(async () => { FiltreDurum = DurumFiltreleri[0]; FiltreTarih = null; await ListeleAsync(); });
        OnaylaCommand = new AsyncCommand(() => DurumDegistirAsync(true), () => Secili?.Bekliyor == true);
        ReddetCommand = new AsyncCommand(() => DurumDegistirAsync(false), () => Secili?.Bekliyor == true);
        EkleCommand = new AsyncCommand(EkleAsync);
    }

    public override string Baslik => "Randevular";
    public override string Simge => "\uE787";
    public List<Secenek<RandevuDurumu?>> DurumFiltreleri { get; }
    public ObservableCollection<RandevuSatiri> Randevular { get; } = new();
    public ObservableCollection<IlanSatiri> Ilanlar { get; } = new();
    public ObservableCollection<MusteriSatiri> Musteriler { get; } = new();

    public Secenek<RandevuDurumu?> FiltreDurum { get => _fDurum; set => Ata(ref _fDurum, value); }
    /// <summary>Yerel (Türkiye) takvim günü; boşsa tüm tarihler.</summary>
    public DateTime? FiltreTarih { get => _fTarih; set => Ata(ref _fTarih, value); }
    public string ToplamMetni => $"{Randevular.Count} randevu";

    public RandevuSatiri? Secili
    {
        get => _secili;
        set { if (Ata(ref _secili, value)) { OnaylaCommand.YenidenDegerlendir(); ReddetCommand.YenidenDegerlendir(); } }
    }

    public IlanSatiri? YeniIlan { get => _yIlan; set => Ata(ref _yIlan, value); }
    public MusteriSatiri? YeniMusteri { get => _yMusteri; set => Ata(ref _yMusteri, value); }
    public string YeniAd { get => _yAd; set => Ata(ref _yAd, value); }
    public string YeniTelefon { get => _yTel; set => Ata(ref _yTel, value); }
    public DateTime? YeniTarih { get => _yTarih; set => Ata(ref _yTarih, value); }
    public string YeniSaat { get => _ySaat; set => Ata(ref _ySaat, value); }
    public string YeniNot { get => _yNot; set => Ata(ref _yNot, value); }

    public AsyncCommand FiltreleCommand { get; }
    public AsyncCommand TemizleCommand { get; }
    public AsyncCommand OnaylaCommand { get; }
    public AsyncCommand ReddetCommand { get; }
    public AsyncCommand EkleCommand { get; }

    public override async Task YukleAsync()
    {
        await Calistir(async () =>
        {
            var ilanlar = await Api.IlanlarAsync(new IlanFiltre(Durum: "aktif"));
            var musteriler = await Api.MusterilerAsync();
            PanelViewModel.Doldur(Ilanlar, ilanlar.Select(i => new IlanSatiri(i)));
            PanelViewModel.Doldur(Musteriler, musteriler.Select(m => new MusteriSatiri(m)));
        });
        await ListeleAsync();
    }

    public async Task ListeleAsync()
    {
        List<RandevuDto>? liste = null;
        var tarih = FiltreTarih is { } t ? DateOnly.FromDateTime(t) : (DateOnly?)null;
        if (!await Calistir(async () => liste = await Api.RandevularAsync(FiltreDurum.Deger, tarih)) || liste is null) return;
        PanelViewModel.Doldur(Randevular, liste.Select(r => new RandevuSatiri(r)));
        OnPropertyChanged(nameof(ToplamMetni));
    }

    private async Task DurumDegistirAsync(bool onayla)
    {
        var s = Secili; if (s is null || !s.Bekliyor) return;
        var soru = onayla ? $"{s.Kisi} için {s.Zaman} randevusu onaylansın mı?" : $"{s.Kisi} için {s.Zaman} randevusu reddedilsin mi?";
        if (!Ui.Onayla(soru)) return;
        if (!await Calistir(() => onayla ? Api.RandevuOnaylaAsync(s.Id) : Api.RandevuReddetAsync(s.Id))) return;
        DurumMetni = onayla ? "Randevu onaylandı." : "Randevu reddedildi.";
        await ListeleAsync();
    }

    private async Task EkleAsync()
    {
        RandevuEkleDto dto;
        try
        {
            if (YeniIlan is null) throw new FormHatasi("Bir ilan seçin.");
            if (string.IsNullOrWhiteSpace(YeniAd)) throw new FormHatasi("Ad gerekli.");
            if (string.IsNullOrWhiteSpace(YeniTelefon)) throw new FormHatasi("Telefon gerekli.");
            if (YeniTarih is null) throw new FormHatasi("Tarih seçin.");
            var saat = Etiketler.Saat(YeniSaat, "Saat");
            var yerel = YeniTarih.Value.Date + saat.ToTimeSpan();
            dto = new RandevuEkleDto
            {
                IlanId = YeniIlan.Id, MusteriId = YeniMusteri?.Id, TalepEdenAd = YeniAd.Trim(), TalepEdenTelefon = YeniTelefon.Trim(),
                Baslangic = Zaman.UtcYap(yerel), Not = Etiketler.Bos(YeniNot)
            };
        }
        catch (FormHatasi e) { Ui.Hata(e.Message); return; }

        if (!await Calistir(() => Api.RandevuEkleAsync(dto))) return;
        DurumMetni = "Randevu eklendi.";
        YeniAd = YeniTelefon = YeniNot = ""; YeniMusteri = null;
        await ListeleAsync();
    }
}
