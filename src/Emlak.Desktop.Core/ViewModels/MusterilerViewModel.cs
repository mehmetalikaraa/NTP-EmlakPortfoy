using System.Collections.ObjectModel;
using Emlak.Desktop.Core.Services;
using Emlak.Shared;

namespace Emlak.Desktop.Core.ViewModels;

public record MusteriSatiri(MusteriDto Musteri)
{
    public int Id => Musteri.Id;
    public string Ad => Musteri.AdSoyad;
    public string Telefon => Musteri.Telefon ?? "";
    public string Aranan
    {
        get
        {
            var m = Musteri;
            var p = new List<string>();
            if (m.ArananTur is { } t) p.Add(Etiketler.Tur(t));
            if (m.MinFiyat is not null || m.MaxFiyat is not null)
                p.Add($"{(m.MinFiyat is { } a ? Etiketler.Para(a) : "…")} – {(m.MaxFiyat is { } b ? Etiketler.Para(b) : "…")}");
            if (!string.IsNullOrWhiteSpace(m.ArananIl) || !string.IsNullOrWhiteSpace(m.ArananIlce)) p.Add(string.Join("/", new[] { m.ArananIl, m.ArananIlce }.Where(s => !string.IsNullOrWhiteSpace(s))));
            return string.Join(" · ", p);
        }
    }
}

/// <summary>Müşteri için eşleşen ilan satırı; işaretlenenler portföye girer.</summary>
public class EslesenIlanSatiri : ObservableObject
{
    private bool _secili;
    public EslesenIlanSatiri(EslesenIlanDto e) { E = e; }
    public EslesenIlanDto E { get; }
    public int IlanId => E.Ilan.Id;
    public bool Secili { get => _secili; set => Ata(ref _secili, value); }
    public string Uyum => "%" + E.Uyum;
    public int UyumYuzde => E.Uyum;
    public string Baslik => E.Ilan.Baslik;
    public string Fiyat => Etiketler.Para(E.Ilan.Fiyat);
    public string Konum => $"{E.Ilan.Il} / {E.Ilan.Ilce}";
    public string Oda => E.Ilan.OdaSayisi ?? "";
    public string M2 => E.Ilan.M2?.ToString() ?? "";
}

public class MusteriFormu : ObservableObject
{
    private string _ad = "", _tel = "", _email = "", _not = "", _il = "", _ilce = "", _minF = "", _maxF = "", _minO = "", _maxO = "", _minM = "", _maxM = "";
    private Secenek<IlanTuru?> _tur = Etiketler.TurFiltreleri()[0];

    public string AdSoyad { get => _ad; set => Ata(ref _ad, value); }
    public string Telefon { get => _tel; set => Ata(ref _tel, value); }
    public string Email { get => _email; set => Ata(ref _email, value); }
    public string Not { get => _not; set => Ata(ref _not, value); }
    public Secenek<IlanTuru?> ArananTur { get => _tur; set => Ata(ref _tur, value); }
    public string MinFiyat { get => _minF; set => Ata(ref _minF, value); }
    public string MaxFiyat { get => _maxF; set => Ata(ref _maxF, value); }
    public string ArananIl { get => _il; set => Ata(ref _il, value); }
    public string ArananIlce { get => _ilce; set => Ata(ref _ilce, value); }
    public string MinOda { get => _minO; set => Ata(ref _minO, value); }
    public string MaxOda { get => _maxO; set => Ata(ref _maxO, value); }
    public string MinM2 { get => _minM; set => Ata(ref _minM, value); }
    public string MaxM2 { get => _maxM; set => Ata(ref _maxM, value); }

    public static MusteriFormu Dan(MusteriDto m, IEnumerable<Secenek<IlanTuru?>> turler) => new()
    {
        AdSoyad = m.AdSoyad, Telefon = m.Telefon ?? "", Email = m.Email ?? "", Not = m.Not ?? "",
        ArananTur = turler.First(t => t.Deger == m.ArananTur),
        MinFiyat = m.MinFiyat?.ToString("0.##", Etiketler.Tr) ?? "", MaxFiyat = m.MaxFiyat?.ToString("0.##", Etiketler.Tr) ?? "",
        ArananIl = m.ArananIl ?? "", ArananIlce = m.ArananIlce ?? "",
        MinOda = m.MinOda?.ToString() ?? "", MaxOda = m.MaxOda?.ToString() ?? "", MinM2 = m.MinM2?.ToString() ?? "", MaxM2 = m.MaxM2?.ToString() ?? ""
    };

    public MusteriDto DtoYap(int id = 0)
    {
        if (string.IsNullOrWhiteSpace(AdSoyad)) throw new FormHatasi("Ad soyad gerekli.");
        var minF = Etiketler.Ondalik(MinFiyat, "Asgari fiyat"); var maxF = Etiketler.Ondalik(MaxFiyat, "Azami fiyat");
        var minO = Etiketler.Tamsayi(MinOda, "Asgari oda"); var maxO = Etiketler.Tamsayi(MaxOda, "Azami oda");
        var minM = Etiketler.Tamsayi(MinM2, "Asgari m²"); var maxM = Etiketler.Tamsayi(MaxM2, "Azami m²");
        if (minF > maxF) throw new FormHatasi("Asgari fiyat azami fiyattan büyük olamaz.");
        if (minO > maxO) throw new FormHatasi("Asgari oda sayısı azami oda sayısından büyük olamaz.");
        if (minM > maxM) throw new FormHatasi("Asgari m² azami m²'den büyük olamaz.");
        return new MusteriDto
        {
            Id = id, AdSoyad = AdSoyad.Trim(), Telefon = Etiketler.Bos(Telefon), Email = Etiketler.Bos(Email), Not = Etiketler.Bos(Not),
            ArananTur = ArananTur.Deger, MinFiyat = minF, MaxFiyat = maxF, ArananIl = Etiketler.Bos(ArananIl), ArananIlce = Etiketler.Bos(ArananIlce),
            MinOda = minO, MaxOda = maxO, MinM2 = minM, MaxM2 = maxM
        };
    }
}

public class MusterilerViewModel : SayfaViewModel
{
    private MusteriSatiri? _secili;
    private MusteriFormu _form = new();
    private string _arama = "";

    public MusterilerViewModel(Baglam b) : base(b)
    {
        TurSecenekleri = Etiketler.TurFiltreleri().Select(t => t.Deger is null ? new Secenek<IlanTuru?>("Fark etmez", null) : t).ToList();
        _form.ArananTur = TurSecenekleri[0];
        AraCommand = new AsyncCommand(ListeleAsync);
        YeniCommand = new RelayCommand(Yeni);
        KaydetCommand = new AsyncCommand(KaydetAsync);
        SilCommand = new AsyncCommand(SilAsync, () => Secili is not null);
        EslesenleriBulCommand = new AsyncCommand(EslesenleriBulAsync, () => Secili is not null);
        PortfoyOlusturCommand = new AsyncCommand(PortfoyOlusturAsync, () => Secili is not null && Eslesenler.Any(e => e.Secili));
        TumunuSecCommand = new RelayCommand(() => { foreach (var e in Eslesenler) e.Secili = true; });
        Eslesenler.CollectionChanged += (_, _) => PortfoyOlusturCommand.YenidenDegerlendir();
    }

    public override string Baslik => "Müşteriler";
    public override string Simge => "\uE716";
    public List<Secenek<IlanTuru?>> TurSecenekleri { get; }
    public ObservableCollection<MusteriSatiri> Musteriler { get; } = new();
    public ObservableCollection<EslesenIlanSatiri> Eslesenler { get; } = new();

    public string Arama { get => _arama; set => Ata(ref _arama, value); }
    public MusteriFormu Form { get => _form; private set => Ata(ref _form, value); }
    public string FormBasligi => Secili is null ? "Yeni müşteri" : Secili.Ad;
    public int SeciliEslesenSayisi => Eslesenler.Count(e => e.Secili);

    public MusteriSatiri? Secili
    {
        get => _secili;
        set
        {
            if (!Ata(ref _secili, value)) return;
            if (value is not null) { Form = MusteriFormu.Dan(value.Musteri, TurSecenekleri); Eslesenler.Clear(); }
            OnPropertyChanged(nameof(FormBasligi));
            SilCommand.YenidenDegerlendir(); EslesenleriBulCommand.YenidenDegerlendir(); PortfoyOlusturCommand.YenidenDegerlendir();
        }
    }

    public AsyncCommand AraCommand { get; }
    public RelayCommand YeniCommand { get; }
    public AsyncCommand KaydetCommand { get; }
    public AsyncCommand SilCommand { get; }
    public AsyncCommand EslesenleriBulCommand { get; }
    public AsyncCommand PortfoyOlusturCommand { get; }
    public RelayCommand TumunuSecCommand { get; }

    public override Task YukleAsync() => ListeleAsync();

    public async Task ListeleAsync() => await ListeleAsync(null);

    private async Task ListeleAsync(int? seciliId)
    {
        var onceki = seciliId ?? Secili?.Id;
        List<MusteriDto>? liste = null;
        if (!await Calistir(async () => liste = await Api.MusterilerAsync(Etiketler.Bos(Arama))) || liste is null) return;
        PanelViewModel.Doldur(Musteriler, liste.Select(m => new MusteriSatiri(m)));
        var s = onceki is null ? null : Musteriler.FirstOrDefault(m => m.Id == onceki);
        if (s is not null) { _secili = null; Secili = s; } else if (Secili is not null) Yeni();
    }

    private void Yeni()
    {
        _secili = null; OnPropertyChanged(nameof(Secili)); OnPropertyChanged(nameof(FormBasligi));
        Form = new MusteriFormu { ArananTur = TurSecenekleri[0] };
        Eslesenler.Clear();
        SilCommand.YenidenDegerlendir(); EslesenleriBulCommand.YenidenDegerlendir(); PortfoyOlusturCommand.YenidenDegerlendir();
    }

    private async Task KaydetAsync()
    {
        MusteriDto dto;
        try { dto = Form.DtoYap(Secili?.Id ?? 0); }
        catch (FormHatasi e) { Ui.Hata(e.Message); return; }
        var yeni = Secili is null;
        MusteriDto? kayit = null;
        if (!await Calistir(async () => kayit = yeni ? await Api.MusteriEkleAsync(dto) : await Api.MusteriGuncelleAsync(dto.Id, dto)) || kayit is null) return;
        DurumMetni = yeni ? "Müşteri eklendi." : "Müşteri güncellendi.";
        await ListeleAsync(kayit.Id);
    }

    private async Task SilAsync()
    {
        var s = Secili; if (s is null) return;
        if (!Ui.Onayla($"'{s.Ad}' müşterisi silinecek. Emin misiniz?")) return;
        if (!await Calistir(() => Api.MusteriSilAsync(s.Id))) return;
        DurumMetni = "Müşteri silindi.";
        Yeni();
        await ListeleAsync();
    }

    private async Task EslesenleriBulAsync()
    {
        var s = Secili; if (s is null) return;
        List<EslesenIlanDto>? liste = null;
        if (!await Calistir(async () => liste = await Api.EslesenIlanlarAsync(s.Id)) || liste is null) return;
        foreach (var e in Eslesenler) e.PropertyChanged -= SecimDegisti;
        PanelViewModel.Doldur(Eslesenler, liste.Select(x => new EslesenIlanSatiri(x)));
        foreach (var e in Eslesenler) e.PropertyChanged += SecimDegisti;
        DurumMetni = liste.Count == 0 ? "Bu müşterinin kriterlerine uyan aktif ilan yok." : $"{liste.Count} eşleşen ilan bulundu. Portföye eklemek istediklerinizi işaretleyin.";
        OnPropertyChanged(nameof(SeciliEslesenSayisi));
    }

    private void SecimDegisti(object? o, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EslesenIlanSatiri.Secili)) return;
        OnPropertyChanged(nameof(SeciliEslesenSayisi));
        PortfoyOlusturCommand.YenidenDegerlendir();
    }

    private async Task PortfoyOlusturAsync()
    {
        var m = Secili; if (m is null) return;
        var idler = Eslesenler.Where(e => e.Secili).Select(e => e.IlanId).ToList();
        if (idler.Count == 0) { Ui.Bilgi("Önce portföye eklenecek ilanları işaretleyin."); return; }
        // Önce kaydetme yeri sorulur; iptalde sunucuda boşuna portföy geçmişi oluşmaz.
        var oneri = $"portfoy-{DosyaAdiTemizle(m.Ad)}-{DateTime.Now:yyyyMMdd}.pdf";
        var yol = Ui.PdfKaydetYoluSec(oneri);
        if (string.IsNullOrEmpty(yol)) return;
        PdfSonuc? pdf = null;
        if (!await Calistir(async () =>
        {
            pdf = await Api.PortfoyOlusturAsync(m.Id, idler);
            B.Dosya.YazBayt(yol, pdf.Icerik);
        }) || pdf is null) return;
        DurumMetni = $"Portföy PDF'i kaydedildi: {yol}";
        Ui.DosyaAc(yol);
    }

    internal static string DosyaAdiTemizle(string s)
    {
        var gecersiz = Path.GetInvalidFileNameChars();
        var t = new string(s.Select(c => gecersiz.Contains(c) || c == ' ' ? '-' : c).ToArray()).Trim('-');
        return t.Length == 0 ? "musteri" : t;
    }
}
