using Emlak.Desktop.Core.Services;
using System.Collections.ObjectModel;
using Emlak.Shared;

namespace Emlak.Desktop.Core.ViewModels;

public record RandevuSatiri(RandevuDto Randevu)
{
    public int Id => Randevu.Id;
    public string Zaman => Zaman_.YerelDen(Randevu.Baslangic).ToString("dd.MM.yyyy HH:mm");
    public string Saat => Zaman_.YerelDen(Randevu.Baslangic).ToString("HH:mm") + "–" + Zaman_.YerelDen(Randevu.Bitis).ToString("HH:mm");
    public string Ilan => Randevu.IlanBaslik ?? $"İlan #{Randevu.IlanId}";
    public string Kisi => Randevu.TalepEdenAd;
    public string Telefon => Randevu.TalepEdenTelefon;
    public string Durum => Etiketler.RandevuDurum(Randevu.Durum);
    public bool Bekliyor => Randevu.Durum == RandevuDurumu.Bekliyor;
    public string? Not => Randevu.Not;
}

// 'Zaman' sınıfı ile kısa takma ad (kayıt içinde Zaman özelliğiyle çakışmasın diye).
internal static class Zaman_
{
    public static DateTime YerelDen(DateTime utc) => Emlak.Desktop.Core.Zaman.YerelDen(utc);
}

public record GrafikCubugu(string Etiket, int Sayi, double Yukseklik, double Sol, double Ust);

public class PanelViewModel : SayfaViewModel
{
    public const double GrafikYukseklik = 140;
    public const double CubukAraligi = 40;

    private int _bekleyen, _aktifIlan, _musteri;

    public PanelViewModel(Baglam b) : base(b) { YenileCommand = new AsyncCommand(YukleAsync); }

    public override string Baslik => "Panel";
    public override string Simge => "\uE80A";
    public AsyncCommand YenileCommand { get; }

    public int BekleyenRandevuSayisi { get => _bekleyen; private set => Ata(ref _bekleyen, value); }
    public int AktifIlanSayisi { get => _aktifIlan; private set => Ata(ref _aktifIlan, value); }
    public int MusteriSayisi { get => _musteri; private set => Ata(ref _musteri, value); }

    public ObservableCollection<RandevuSatiri> BugunkuRandevular { get; } = new();
    public ObservableCollection<IlanIlgiDto> EnCokIlgiGoren { get; } = new();
    public ObservableCollection<IlanIlgiDto> IlanBasinaIlgi { get; } = new();
    public ObservableCollection<GrafikCubugu> Grafik { get; } = new();

    public string BugunBosMetni => BugunkuRandevular.Count == 0 ? "Bugün için randevu yok." : "";
    public double GrafikAlanYuksekligi => GrafikYukseklik + 36;
    public double GrafikAlanGenisligi => 14 * CubukAraligi;
    private int _toplamGoruntulenme;
    public int ToplamGoruntulenme { get => _toplamGoruntulenme; private set => Ata(ref _toplamGoruntulenme, value); }
    private int _grafikMaks;
    /// <summary>Grafiğin en büyük değeri (Y ekseni etiketi).</summary>
    public int GrafikMaks { get => _grafikMaks; private set { if (Ata(ref _grafikMaks, value)) OnPropertyChanged(nameof(GrafikOrta)); } }
    /// <summary>Y ekseni orta çizgi etiketi.</summary>
    public string GrafikOrta => (GrafikMaks / 2.0).ToString("0.#", Etiketler.Tr);

    public override async Task YukleAsync()
    {
        PanelDto? p = null;
        if (!await Calistir(async () => p = await Api.PanelAsync()) || p is null) return;
        BekleyenRandevuSayisi = p.BekleyenRandevuSayisi;
        AktifIlanSayisi = p.AktifIlanSayisi;
        MusteriSayisi = p.MusteriSayisi;
        Doldur(BugunkuRandevular, p.BugunkuRandevular.Select(r => new RandevuSatiri(r)));
        Doldur(EnCokIlgiGoren, p.EnCokIlgiGoren);
        Doldur(IlanBasinaIlgi, p.IlanBasinaIlgi.OrderByDescending(i => i.Goruntulenme + i.Favori));
        Doldur(Grafik, GrafikHesapla(p.SonOnDortGun));
        ToplamGoruntulenme = p.SonOnDortGun.Sum(g => g.Sayi);
        GrafikMaks = p.SonOnDortGun.Count == 0 ? 0 : p.SonOnDortGun.Max(g => g.Sayi);
        OnPropertyChanged(nameof(BugunBosMetni));
    }

    /// <summary>Çubuk yüksekliklerini en büyük değere göre ölçekler (en az 1 px'lik görünür çubuk, 0 ise düz çizgi).</summary>
    public static List<GrafikCubugu> GrafikHesapla(IReadOnlyList<GunlukGoruntulenmeDto> gunler)
    {
        var max = Math.Max(gunler.Count == 0 ? 0 : gunler.Max(g => g.Sayi), 1);
        var sonuc = new List<GrafikCubugu>();
        for (int i = 0; i < gunler.Count; i++)
        {
            var g = gunler[i];
            var yuk = g.Sayi == 0 ? 1.0 : Math.Max(2.0, (double)g.Sayi / max * GrafikYukseklik);
            sonuc.Add(new GrafikCubugu(g.Tarih.ToString("dd.MM"), g.Sayi, yuk, i * CubukAraligi, GrafikYukseklik - yuk));
        }
        return sonuc;
    }

    internal static void Doldur<T>(ObservableCollection<T> hedef, IEnumerable<T> kaynak)
    {
        hedef.Clear();
        foreach (var x in kaynak) hedef.Add(x);
    }
}
