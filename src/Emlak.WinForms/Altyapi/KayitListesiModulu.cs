using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// "Liste + Yeni/Düzenle/Sil" kalıbındaki sayfaların ortak atası (kalıtım + generic).
/// Türev; sütunları, veriyi ve üç işlemi (yeni, düzenle, sil) sağlar. Türevin kurucusu en sonda <see cref="Kur"/> çağırmalıdır
/// (sanal metotlar türev alanları hazır olduktan sonra çalışsın diye).
/// </summary>
public abstract class KayitListesiModulu<TSatir> : ModulKontrolu where TSatir : class, ISatirModeli
{
    protected KayitListesiModulu(UygulamaBaglami baglam, string baslik, string kayitAdi) : base(baglam, baslik)
    {
        KayitAdi = kayitAdi;
        Grid = UiYardimcisi.GridOlustur(out var view);
        Gorunum = view;
    }

    protected GridControl Grid { get; }
    protected GridView Gorunum { get; }

    /// <summary>İletilerde kullanılan küçük harfli ad (ör. "müşteri").</summary>
    protected string KayitAdi { get; }

    /// <summary>Liste boşken gösterilen ikon.</summary>
    protected virtual string? BosDurumIkonu => null;

    protected TSatir? Secili => UiYardimcisi.Secili<TSatir>(Gorunum);

    protected abstract void KolonlariOlustur(GridView view);
    protected abstract Task<IReadOnlyList<TSatir>> SatirlariGetirAsync();

    /// <summary>Yeni kayıt penceresini açar; kaydedildiyse true.</summary>
    protected abstract bool YeniKayitPenceresi();

    /// <summary>Düzenleme penceresini açar (gerekirse kaydı yeniden okur); kaydedildiyse true.</summary>
    protected abstract Task<bool> DuzenlePenceresiAsync(TSatir satir);

    protected abstract Task SilAsync(TSatir satir);

    /// <summary>Standart düğmelerin yanına eklenen özel düğmeler.</summary>
    protected virtual IEnumerable<(string Metin, Func<Task> Eylem)> EkDugmeler() => Enumerable.Empty<(string, Func<Task>)>();

    protected void Kur()
    {
        UiYardimcisi.GizliIdKolonu(Gorunum);
        KolonlariOlustur(Gorunum);
        UiYardimcisi.SatirCiftTiklama(Gorunum, DuzenleAsync);
        UiYardimcisi.BosDurum(Gorunum, $"Henüz {KayitAdi} kaydı yok. \"Yeni {KayitAdi}\" ile ekleyebilirsiniz.", BosDurumIkonu);

        var dugmeler = new List<(string Metin, Func<Task> Eylem)>
        {
            ($"Yeni {KayitAdi}", YeniAsync),
            ("Düzenle", DuzenleAsync),
            ("Sil", SilTiklandiAsync)
        };
        dugmeler.AddRange(EkDugmeler());
        dugmeler.Add(("Yenile", YenileAsync));

        var arac = UiYardimcisi.AracCubugu(dugmeler.ToArray());
        var kart = new KartPaneli(ic: 6) { Dock = DockStyle.Fill };
        kart.Controls.Add(Grid);
        IcerikAlani.Controls.Add(kart);
        IcerikAlani.Controls.Add(arac);
        kart.BringToFront();
    }

    protected override async Task VeriYukleAsync()
    {
        var odak = Secili?.Id;
        Grid.DataSource = (await SatirlariGetirAsync()).ToList();
        UiYardimcisi.IdyeOdaklan(Gorunum, odak);
    }

    /// <summary>Seçili satırı döndürür; yoksa kullanıcıyı uyarır.</summary>
    protected TSatir? SeciliyiZorunluKil()
    {
        var s = Secili;
        if (s is null) Mesajlar.Bilgi($"Önce listeden bir {KayitAdi} seçin.");
        return s;
    }

    private async Task YeniAsync()
    {
        if (YeniKayitPenceresi()) await YenileAsync();
    }

    private async Task DuzenleAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        if (await DuzenlePenceresiAsync(satir)) await YenileAsync();
    }

    private async Task SilTiklandiAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        if (!Mesajlar.Onay($"Seçili {KayitAdi} silinecek. Emin misiniz?", "Silme onayı")) return;
        if (await GuvenliCalistirAsync(() => SilAsync(satir))) await YenileAsync();
    }
}
