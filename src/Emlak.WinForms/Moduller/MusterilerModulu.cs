using DevExpress.XtraGrid.Views.Grid;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Formlar;

namespace Emlak.WinForms.Moduller;

/// <summary>Müşteriler: CRUD, arama kriterleri ve "Eşleşen ilanlar" (uyum yüzdesi + portföy PDF).</summary>
public sealed class MusterilerModulu : KayitListesiModulu<MusteriSatiri>
{
    public MusterilerModulu(UygulamaBaglami baglam) : base(baglam, "Müşteriler", "müşteri") => Kur();

    protected override string? BosDurumIkonu => Tasarim.IkKisiler;

    protected override void KolonlariOlustur(GridView view)
    {
        var ad = UiYardimcisi.Kolon(view, nameof(MusteriSatiri.AdSoyad), "Ad soyad", 180);
        UiYardimcisi.Kolon(view, nameof(MusteriSatiri.Telefon), "Telefon", 135);
        UiYardimcisi.Kolon(view, nameof(MusteriSatiri.Email), "E-posta", 150);
        UiYardimcisi.Kolon(view, nameof(MusteriSatiri.ArananTur), "Aranan tür", 105);
        UiYardimcisi.Kolon(view, nameof(MusteriSatiri.Butce), "Bütçe", 175);
        UiYardimcisi.Kolon(view, nameof(MusteriSatiri.Konum), "Konum", 130);
        UiYardimcisi.Kolon(view, nameof(MusteriSatiri.Oda), "Oda", 105);
        UiYardimcisi.Kolon(view, nameof(MusteriSatiri.Alan), "Alan", 100);
        UiYardimcisi.TarihKolonu(view, nameof(MusteriSatiri.Kayit), "Kayıt", "dd.MM.yyyy", 85);
        UiYardimcisi.KayitSayisiGoster(view, ad);
    }

    protected override IEnumerable<(string Metin, Func<Task> Eylem)> EkDugmeler()
    {
        yield return ("Eşleşen ilanlar / Portföy", EslesenIlanlariAcAsync);
        yield return ("Görüşmeler", GorusmeleriAcAsync);
        yield return ("WhatsApp", WhatsAppAcAsync);
    }

    protected override async Task<IReadOnlyList<MusteriSatiri>> SatirlariGetirAsync()
    {
        var liste = await Baglam.Servisler.CalistirAsync((k, ct) => k.Musteriler.ListeleAsync(null, ct));
        return liste.Select(m => new MusteriSatiri(m)).ToList();
    }

    protected override bool YeniKayitPenceresi()
    {
        using var f = new MusteriDuzenleFormu(Baglam, new MusteriDuzenlemeModeli());
        return f.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override async Task<bool> DuzenlePenceresiAsync(MusteriSatiri satir)
    {
        var musteri = await GuvenliGetirAsync(() => Baglam.Servisler.CalistirAsync((k, ct) => k.Musteriler.GetirAsync(satir.Id, ct)));
        if (musteri is null) return false;
        using var f = new MusteriDuzenleFormu(Baglam, MusteriDuzenlemeModeli.Musteriden(musteri));
        return f.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override Task SilAsync(MusteriSatiri satir) =>
        Baglam.Servisler.CalistirAsync((k, ct) => k.Musteriler.SilAsync(satir.Id, ct));

    /// <summary>Bildirimden gelen müşteriyi listede seçili yapar.</summary>
    public void MusteriyeGit(int id) => UiYardimcisi.IdyeOdaklan(Gorunum, id);

    private Task GorusmeleriAcAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return Task.CompletedTask;
        using var f = new GorusmeGecmisiFormu(Baglam, satir.Id, satir.AdSoyad);
        f.ShowDialog(FindForm());
        return Task.CompletedTask;
    }

    private Task WhatsAppAcAsync()
    {
        if (SeciliyiZorunluKil() is { } satir)
            WhatsAppGonderici.Ac(Baglam, satir.Telefon, Emlak.Data.Services.WhatsApp.Selam(satir.AdSoyad) + " ");
        return Task.CompletedTask;
    }

    private Task EslesenIlanlariAcAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return Task.CompletedTask;
        using var f = new EslesenIlanlarFormu(Baglam, satir.Id, satir.AdSoyad);
        f.ShowDialog(FindForm());
        return Task.CompletedTask;
    }
}
