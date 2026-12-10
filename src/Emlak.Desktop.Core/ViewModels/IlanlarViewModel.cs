using System.Collections.ObjectModel;
using Emlak.Desktop.Core.Services;
using Emlak.Shared;

namespace Emlak.Desktop.Core.ViewModels;

public record IlanSatiri(IlanDto Ilan)
{
    public int Id => Ilan.Id;
    public string Baslik => Ilan.Baslik;
    public string Tur => Etiketler.Tur(Ilan.Tur);
    public string Tip => Etiketler.Tip(Ilan.Tip);
    public string Fiyat => Etiketler.Para(Ilan.Fiyat);
    public string Konum => string.Join(" / ", new[] { Ilan.Il, Ilan.Ilce, Ilan.Mahalle }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public string Oda => Ilan.OdaSayisi ?? "";
    public string M2 => Ilan.M2?.ToString() ?? "";
    public string Durum => Etiketler.Durum(Ilan.Durum);
    public int Goruntulenme => Ilan.GoruntulenmeSayisi;
    public int FotoSayisi => Ilan.Fotograflar.Count;
}

public record FotografSatiri(FotografDto Foto, string Url);

public class IlanlarViewModel : SayfaViewModel
{
    private IlanSatiri? _secili;
    private Secenek<IlanDurumu?> _fDurum;
    private Secenek<IlanTuru?> _fTur;
    private Secenek<IlanTipi?> _fTip;
    private string _fIl = "", _fIlce = "", _fArama = "", _fMinFiyat = "", _fMaxFiyat = "";
    private Secenek<IlanDurumu> _yeniDurum;
    private FotografSatiri? _seciliFoto;
    private IlanFormu _form = new();

    public IlanlarViewModel(Baglam b) : base(b)
    {
        DurumFiltreleri = Etiketler.DurumFiltreleri(); TurFiltreleri = Etiketler.TurFiltreleri(); TipFiltreleri = Etiketler.TipFiltreleri();
        _fDurum = DurumFiltreleri[0]; _fTur = TurFiltreleri[0]; _fTip = TipFiltreleri[0];
        DurumSecenekleri = Etiketler.Durumlar(); _yeniDurum = DurumSecenekleri[0];
        Turler = Etiketler.Turler(); Tipler = Etiketler.Tipler();
        AraCommand = new AsyncCommand(() => ListeleAsync());
        TemizleCommand = new AsyncCommand(async () => { FiltreyiSifirla(); await ListeleAsync(); });
        YeniCommand = new RelayCommand(Yeni);
        KaydetCommand = new AsyncCommand(KaydetAsync);
        SilCommand = new AsyncCommand(SilAsync, () => Secili is not null);
        DurumDegistirCommand = new AsyncCommand(DurumDegistirAsync, () => Secili is not null);
        FotografYukleCommand = new AsyncCommand(FotografYukleAsync, () => Secili is not null);
        FotografSilCommand = new AsyncCommand(FotografSilAsync, () => SeciliFoto is not null);
        LinkKopyalaCommand = new RelayCommand(LinkKopyala, () => Secili is not null);
        Yeni();
    }

    public override string Baslik => "İlanlar";
    public override string Simge => "\uE80F";

    public List<Secenek<IlanDurumu?>> DurumFiltreleri { get; }
    public List<Secenek<IlanTuru?>> TurFiltreleri { get; }
    public List<Secenek<IlanTipi?>> TipFiltreleri { get; }
    public List<Secenek<IlanDurumu>> DurumSecenekleri { get; }
    public List<Secenek<IlanTuru>> Turler { get; }
    public List<Secenek<IlanTipi>> Tipler { get; }

    public Secenek<IlanDurumu?> FiltreDurum { get => _fDurum; set => Ata(ref _fDurum, value); }
    public Secenek<IlanTuru?> FiltreTur { get => _fTur; set => Ata(ref _fTur, value); }
    public Secenek<IlanTipi?> FiltreTip { get => _fTip; set => Ata(ref _fTip, value); }
    public string FiltreIl { get => _fIl; set => Ata(ref _fIl, value); }
    public string FiltreIlce { get => _fIlce; set => Ata(ref _fIlce, value); }
    public string FiltreArama { get => _fArama; set => Ata(ref _fArama, value); }
    public string FiltreMinFiyat { get => _fMinFiyat; set => Ata(ref _fMinFiyat, value); }
    public string FiltreMaxFiyat { get => _fMaxFiyat; set => Ata(ref _fMaxFiyat, value); }

    public ObservableCollection<IlanSatiri> Ilanlar { get; } = new();
    public ObservableCollection<EvSahibiSecenegi> EvSahipleri { get; } = new();
    public ObservableCollection<FotografSatiri> Fotograflar { get; } = new();

    public IlanFormu Form { get => _form; private set => Ata(ref _form, value); }
    public Secenek<IlanDurumu> YeniDurum { get => _yeniDurum; set => Ata(ref _yeniDurum, value); }
    public FotografSatiri? SeciliFoto { get => _seciliFoto; set { if (Ata(ref _seciliFoto, value)) FotografSilCommand.YenidenDegerlendir(); } }
    public string ToplamMetni => $"{Ilanlar.Count} ilan";
    public string FormBasligi => Secili is null ? "Yeni ilan" : $"İlan #{Secili.Id}";

    public IlanSatiri? Secili
    {
        get => _secili;
        set
        {
            if (!Ata(ref _secili, value)) return;
            if (value is not null) FormuDoldur(value.Ilan);
            OnPropertyChanged(nameof(FormBasligi));
            SilCommand.YenidenDegerlendir(); DurumDegistirCommand.YenidenDegerlendir();
            FotografYukleCommand.YenidenDegerlendir(); LinkKopyalaCommand.YenidenDegerlendir();
        }
    }

    public AsyncCommand AraCommand { get; }
    public AsyncCommand TemizleCommand { get; }
    public RelayCommand YeniCommand { get; }
    public AsyncCommand KaydetCommand { get; }
    public AsyncCommand SilCommand { get; }
    public AsyncCommand DurumDegistirCommand { get; }
    public AsyncCommand FotografYukleCommand { get; }
    public AsyncCommand FotografSilCommand { get; }
    public RelayCommand LinkKopyalaCommand { get; }

    public override async Task YukleAsync()
    {
        await Calistir(async () =>
        {
            var sahipler = await Api.EvSahipleriAsync();
            PanelViewModel.Doldur(EvSahipleri, new[] { new EvSahibiSecenegi(0, "(Yok)") }.Concat(sahipler.Select(s => new EvSahibiSecenegi(s.Id, s.AdSoyad))));
        });
        await ListeleAsync();
    }

    private void FiltreyiSifirla()
    {
        FiltreDurum = DurumFiltreleri[0]; FiltreTur = TurFiltreleri[0]; FiltreTip = TipFiltreleri[0];
        FiltreIl = FiltreIlce = FiltreArama = FiltreMinFiyat = FiltreMaxFiyat = "";
    }

    public async Task ListeleAsync(int? seciliId = null)
    {
        var oncekiId = seciliId ?? Secili?.Id;
        List<IlanDto>? liste = null;
        if (!await Calistir(async () =>
        {
            var f = new IlanFiltre(
                FiltreDurum.Deger is { } d ? Etiketler.ApiAdi(d) : null, FiltreTur.Deger is { } t ? Etiketler.ApiAdi(t) : null,
                FiltreTip.Deger is { } p ? Etiketler.ApiAdi(p) : null, Etiketler.Bos(FiltreIl), Etiketler.Bos(FiltreIlce),
                Etiketler.Ondalik(FiltreMinFiyat, "Asgari fiyat"), Etiketler.Ondalik(FiltreMaxFiyat, "Azami fiyat"), Etiketler.Bos(FiltreArama));
            liste = await Api.IlanlarAsync(f);
        }) || liste is null) return;
        PanelViewModel.Doldur(Ilanlar, liste.Select(i => new IlanSatiri(i)));
        OnPropertyChanged(nameof(ToplamMetni));
        var yeniSecili = oncekiId is null ? null : Ilanlar.FirstOrDefault(i => i.Id == oncekiId);
        if (yeniSecili is not null) { _secili = null; Secili = yeniSecili; } // formu sunucudaki güncel veriyle yenile
        else if (Secili is not null) Yeni();
    }

    private void Yeni()
    {
        _secili = null; OnPropertyChanged(nameof(Secili)); OnPropertyChanged(nameof(FormBasligi));
        Form = new IlanFormu();
        Fotograflar.Clear(); SeciliFoto = null;
        SilCommand.YenidenDegerlendir(); DurumDegistirCommand.YenidenDegerlendir();
        FotografYukleCommand.YenidenDegerlendir(); LinkKopyalaCommand.YenidenDegerlendir();
    }

    private void FormuDoldur(IlanDto i)
    {
        Form = IlanFormu.Dan(i);
        PanelViewModel.Doldur(Fotograflar, i.Fotograflar.OrderBy(f => f.Sira).Select(f => new FotografSatiri(f, Api.FotoUrl(f.Url))));
        SeciliFoto = null;
        YeniDurum = DurumSecenekleri.First(d => d.Deger == i.Durum);
    }

    public async Task KaydetAsync()
    {
        IlanKaydetDto dto;
        try { dto = Form.DtoYap(); }
        catch (FormHatasi e) { Ui.Hata(e.Message); return; }

        var yeni = Secili is null;
        IlanDto? kayit = null;
        if (!await Calistir(async () => kayit = yeni ? await Api.IlanEkleAsync(dto) : await Api.IlanGuncelleAsync(Secili!.Id, dto)) || kayit is null) return;
        DurumMetni = yeni ? "İlan eklendi." : "İlan güncellendi.";
        await ListeleAsync(kayit.Id);

        if (yeni)
        {
            // Yeni ilana uyan müşterileri göster
            List<EslesenMusteriDto>? eslesen = null;
            if (await Calistir(async () => eslesen = await Api.EslesenMusterilerAsync(kayit.Id)) && eslesen is { Count: > 0 })
                Ui.YeniIlanEslesmeleriniGoster(new YeniIlanEslesmeViewModel(kayit, eslesen));
        }
    }

    private async Task SilAsync()
    {
        var s = Secili; if (s is null) return;
        if (!Ui.Onayla($"'{s.Baslik}' ilanı ve fotoğrafları kalıcı olarak silinecek. Emin misiniz?")) return;
        if (!await Calistir(() => Api.IlanSilAsync(s.Id))) return;
        DurumMetni = "İlan silindi.";
        Yeni();
        await ListeleAsync();
    }

    private async Task DurumDegistirAsync()
    {
        var s = Secili; if (s is null) return;
        if (!await Calistir(() => Api.IlanDurumDegistirAsync(s.Id, YeniDurum.Deger))) return;
        DurumMetni = $"Durum '{YeniDurum.Etiket}' olarak değiştirildi.";
        await ListeleAsync(s.Id);
    }

    private async Task FotografYukleAsync()
    {
        var s = Secili; if (s is null) return;
        var dosyalar = Ui.FotografSec();
        if (dosyalar.Count == 0) return;
        int yuklenen = 0;
        foreach (var yol in dosyalar)
        {
            if (!await Calistir(async () => await Api.FotografYukleAsync(s.Id, Path.GetFileName(yol), B.Dosya.OkuBayt(yol)))) break;
            yuklenen++;
        }
        if (yuklenen > 0) DurumMetni = $"{yuklenen} fotoğraf yüklendi.";
        await ListeleAsync(s.Id);
    }

    private async Task FotografSilAsync()
    {
        var s = Secili; var f = SeciliFoto; if (s is null || f is null) return;
        if (!Ui.Onayla("Seçili fotoğraf silinsin mi?")) return;
        if (!await Calistir(() => Api.FotografSilAsync(s.Id, f.Foto.Id))) return;
        DurumMetni = "Fotoğraf silindi.";
        await ListeleAsync(s.Id);
    }

    private void LinkKopyala()
    {
        if (Secili is null) return;
        var link = Api.IlanLinki(Secili.Ilan.HerkeseAcikKod);
        Ui.PanoyaKopyala(link);
        DurumMetni = "İlan linki panoya kopyalandı: " + link;
    }
}

/// <summary>Id = 0: ev sahibi yok.</summary>
public record EvSahibiSecenegi(int Id, string Ad)
{
    public override string ToString() => Ad;
}

/// <summary>İlan düzenleme formu; sayısal alanlar metin olarak tutulur, kaydederken ayrıştırılır.</summary>
public class IlanFormu : ObservableObject
{
    private string _baslik = "", _aciklama = "", _fiyat = "", _il = "", _ilce = "", _mahalle = "", _oda = "", _m2 = "", _yas = "", _kat = "";
    private IlanTuru _tur; private IlanTipi _tip; private int _evSahibiId;

    public string Baslik { get => _baslik; set => Ata(ref _baslik, value); }
    public string Aciklama { get => _aciklama; set => Ata(ref _aciklama, value); }
    public IlanTuru Tur { get => _tur; set => Ata(ref _tur, value); }
    public IlanTipi Tip { get => _tip; set => Ata(ref _tip, value); }
    public string Fiyat { get => _fiyat; set => Ata(ref _fiyat, value); }
    public string Il { get => _il; set => Ata(ref _il, value); }
    public string Ilce { get => _ilce; set => Ata(ref _ilce, value); }
    public string Mahalle { get => _mahalle; set => Ata(ref _mahalle, value); }
    public string OdaSayisi { get => _oda; set => Ata(ref _oda, value); }
    public string M2 { get => _m2; set => Ata(ref _m2, value); }
    public string BinaYasi { get => _yas; set => Ata(ref _yas, value); }
    public string Kat { get => _kat; set => Ata(ref _kat, value); }
    /// <summary>0 = ev sahibi yok.</summary>
    public int EvSahibiId { get => _evSahibiId; set => Ata(ref _evSahibiId, value); }

    public static IlanFormu Dan(IlanDto i) => new()
    {
        Baslik = i.Baslik, Aciklama = i.Aciklama ?? "", Tur = i.Tur, Tip = i.Tip,
        Fiyat = i.Fiyat.ToString("0.##", Etiketler.Tr), Il = i.Il, Ilce = i.Ilce, Mahalle = i.Mahalle ?? "",
        OdaSayisi = i.OdaSayisi ?? "", M2 = i.M2?.ToString() ?? "", BinaYasi = i.BinaYasi?.ToString() ?? "", Kat = i.Kat?.ToString() ?? "",
        EvSahibiId = i.EvSahibiId ?? 0
    };

    public IlanKaydetDto DtoYap()
    {
        if (string.IsNullOrWhiteSpace(Baslik)) throw new FormHatasi("Başlık gerekli.");
        var fiyat = Etiketler.Ondalik(Fiyat, "Fiyat");
        if (fiyat is null or <= 0) throw new FormHatasi("Fiyat 0'dan büyük olmalı.");
        if (string.IsNullOrWhiteSpace(Il)) throw new FormHatasi("İl gerekli.");
        if (string.IsNullOrWhiteSpace(Ilce)) throw new FormHatasi("İlçe gerekli.");
        var oda = Etiketler.Bos(OdaSayisi);
        if (oda is not null && !System.Text.RegularExpressions.Regex.IsMatch(oda, @"^\d{1,2}(\+\d{1,2})?$"))
            throw new FormHatasi("Oda sayısı '3+1' biçiminde olmalı.");
        return new IlanKaydetDto
        {
            Baslik = Baslik.Trim(), Aciklama = Etiketler.Bos(Aciklama), Tur = Tur, Tip = Tip, Fiyat = fiyat.Value,
            Il = Il.Trim(), Ilce = Ilce.Trim(), Mahalle = Etiketler.Bos(Mahalle), OdaSayisi = oda,
            M2 = Etiketler.Tamsayi(M2, "m²"), BinaYasi = Etiketler.Tamsayi(BinaYasi, "Bina yaşı"), Kat = Etiketler.Tamsayi(Kat, "Kat"),
            EvSahibiId = EvSahibiId == 0 ? null : EvSahibiId
        };
    }
}

/// <summary>Yeni ilan kaydedilince uyan müşterileri gösteren pencerenin ViewModel'i.</summary>
public class YeniIlanEslesmeViewModel
{
    public YeniIlanEslesmeViewModel(IlanDto ilan, IEnumerable<EslesenMusteriDto> eslesenler)
    {
        Baslik = ilan.Baslik;
        Musteriler = eslesenler.Select(e => new EslesenMusteriSatiri(e)).ToList();
        Ozet = $"'{ilan.Baslik}' ilanına uyan {Musteriler.Count} müşteri bulundu.";
    }
    public string Baslik { get; }
    public string Ozet { get; }
    public List<EslesenMusteriSatiri> Musteriler { get; }
}

public record EslesenMusteriSatiri(EslesenMusteriDto E)
{
    public string Ad => E.Musteri.AdSoyad;
    public string Telefon => E.Musteri.Telefon ?? "";
    public string Email => E.Musteri.Email ?? "";
    public string Uyum => "%" + E.Uyum;
    public int UyumYuzde => E.Uyum;
}
