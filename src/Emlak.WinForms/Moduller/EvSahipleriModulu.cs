using DevExpress.XtraGrid.Views.Grid;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Formlar;

namespace Emlak.WinForms.Moduller;

/// <summary>Ev sahipleri CRUD sayfası.</summary>
public sealed class EvSahipleriModulu : KayitListesiModulu<EvSahibiSatiri>
{
    public EvSahipleriModulu(UygulamaBaglami baglam) : base(baglam, "Ev Sahipleri", "ev sahibi") => Kur();

    protected override void KolonlariOlustur(GridView view)
    {
        var ad = UiYardimcisi.Kolon(view, nameof(EvSahibiSatiri.AdSoyad), "Ad soyad", 200);
        UiYardimcisi.Kolon(view, nameof(EvSahibiSatiri.Telefon), "Telefon", 130);
        UiYardimcisi.Kolon(view, nameof(EvSahibiSatiri.Email), "E-posta", 200);
        UiYardimcisi.Kolon(view, nameof(EvSahibiSatiri.Not), "Not", 300);
        UiYardimcisi.KayitSayisiGoster(view, ad);
    }

    protected override async Task<IReadOnlyList<EvSahibiSatiri>> SatirlariGetirAsync()
    {
        var liste = await Baglam.Servisler.CalistirAsync((k, ct) => k.EvSahipleri.ListeleAsync(ct));
        return liste.Select(e => new EvSahibiSatiri(e)).ToList();
    }

    protected override bool YeniKayitPenceresi()
    {
        using var f = new EvSahibiDuzenleFormu(Baglam, new EvSahibiDuzenlemeModeli());
        return f.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override async Task<bool> DuzenlePenceresiAsync(EvSahibiSatiri satir)
    {
        var sahip = await GuvenliGetirAsync(() => Baglam.Servisler.CalistirAsync((k, ct) => k.EvSahipleri.GetirAsync(satir.Id, ct)));
        if (sahip is null) return false;
        using var f = new EvSahibiDuzenleFormu(Baglam, EvSahibiDuzenlemeModeli.Sahipten(sahip));
        return f.ShowDialog(FindForm()) == DialogResult.OK;
    }

    protected override Task SilAsync(EvSahibiSatiri satir) =>
        Baglam.Servisler.CalistirAsync((k, ct) => k.EvSahipleri.SilAsync(satir.Id, ct));
}
