using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.Data.Repositories;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Emlak.WinForms.Formlar;

namespace Emlak.WinForms.Moduller;

/// <summary>İlan listesi ve işlemleri: ekle, düzenle, sil, durum değiştir, fotoğraf, ilan linkini kopyala.</summary>
public sealed class IlanlarModulu : ModulKontrolu
{
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly ComboBoxEdit _durumFiltresi = UiYardimcisi.SecenekKutusu(Etiketler.DurumFiltreleri());

    public IlanlarModulu(UygulamaBaglami baglam) : base(baglam, "İlanlar")
    {
        _grid = UiYardimcisi.GridOlustur(out _view);
        _view.OptionsFind.AlwaysVisible = true;

        UiYardimcisi.GizliIdKolonu(_view);
        var baslik = UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Baslik), "Başlık", 280);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Tur), "Tür", 70);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Tip), "Tip", 70);
        UiYardimcisi.ParaKolonu(_view, nameof(IlanSatiri.Fiyat), "Fiyat (₺)", 110);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Konum), "Konum", 200);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.OdaSayisi), "Oda", 55);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.M2), "m²", 60);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Durum), "Durum", 80);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Goruntulenme), "Görüntülenme", 85);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.FotoSayisi), "Foto", 50);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.EvSahibiAdi), "Ev sahibi", 130);
        UiYardimcisi.TarihKolonu(_view, nameof(IlanSatiri.Olusturma), "Eklenme", "dd.MM.yyyy", 90);
        UiYardimcisi.KayitSayisiGoster(_view, baslik);

        // Durum rengi: satıldı/kiralandı yeşil, pasif gri.
        UiYardimcisi.SatirRengi<IlanSatiri>(_view, s => s.DurumDeger switch
        {
            IlanDurumu.Satildi or IlanDurumu.Kiralandi => UiYardimcisi.DurumYesil,
            IlanDurumu.Pasif => UiYardimcisi.DurumGri,
            _ => null
        });
        UiYardimcisi.SatirCiftTiklama(_view, DuzenleAsync);
        _view.PopupMenuShowing += SagTikMenusu;

        var arac = UiYardimcisi.AracCubugu(
            ("Yeni ilan", YeniAsync),
            ("Düzenle", DuzenleAsync),
            ("Sil", SilAsync),
            ("Durum değiştir ▾", DurumMenusuAsync),
            ("Fotoğraflar", FotograflarAsync),
            ("İlan linkini kopyala", LinkKopyalaAsync),
            ("Yenile", YenileAsync));
        var akis = UiYardimcisi.AkisPaneli(arac);
        _durumFiltresi.Width = 140;
        _durumFiltresi.Margin = new System.Windows.Forms.Padding(12, 5, 0, 0);
        _durumFiltresi.SelectedIndexChanged += async (_, _) => await YenileAsync();
        akis.Controls.Add(new LabelControl { Text = "Durum:", Margin = new System.Windows.Forms.Padding(12, 10, 4, 0), AutoSizeMode = LabelAutoSizeMode.Default });
        akis.Controls.Add(_durumFiltresi);

        IcerikAlani.Controls.Add(_grid);
        IcerikAlani.Controls.Add(arac);
        _grid.BringToFront();
    }

    private IlanSatiri? Secili => UiYardimcisi.Secili<IlanSatiri>(_view);

    private IlanSatiri? SeciliyiZorunluKil()
    {
        var s = Secili;
        if (s is null) Mesajlar.Bilgi("Önce listeden bir ilan seçin.");
        return s;
    }

    protected override async Task VeriYukleAsync()
    {
        var odak = Secili?.Id;
        var filtre = new IlanFiltre { Durum = UiYardimcisi.SecimOku<IlanDurumu?>(_durumFiltresi) };
        var (ilanlar, sahipler) = await Baglam.Servisler.CalistirAsync(async (k, ct) =>
        {
            var i = await IlanYukleyici.TumunuGetirAsync(k.Ilanlar, filtre, ct);
            var s = await k.EvSahipleri.ListeleAsync(ct);
            return (i, s);
        });
        var adlar = sahipler.ToDictionary(x => x.Id, x => x.AdSoyad);
        _grid.DataSource = IlanSatiri.Listele(ilanlar, adlar);
        UiYardimcisi.IdyeOdaklan(_view, odak);
    }

    private async Task YeniAsync()
    {
        using var f = new IlanDuzenleFormu(Baglam, new IlanDuzenlemeModeli());
        if (f.ShowDialog(FindForm()) == DialogResult.OK) await YenileAsync();
    }

    private async Task DuzenleAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        var ilan = await GuvenliGetirAsync(() => Baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.GetirAsync(satir.Id, ct)));
        if (ilan is null) { await YenileAsync(); return; }
        using var f = new IlanDuzenleFormu(Baglam, IlanDuzenlemeModeli.Ilandan(ilan));
        if (f.ShowDialog(FindForm()) == DialogResult.OK || f.FotograflarDegisti) await YenileAsync();
    }

    private async Task SilAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        if (!Mesajlar.Onay($"\"{satir.Baslik}\" ilanı ve fotoğrafları silinecek. Emin misiniz?", "İlanı sil")) return;
        var basarili = await GuvenliCalistirAsync(async () =>
        {
            var dosyalar = await Baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.SilAsync(satir.Id, ct));
            Baglam.Fotograflar.DosyalariSil(dosyalar);
        });
        if (basarili) await YenileAsync();
    }

    private Task DurumMenusuAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return Task.CompletedTask;
        var menu = new ContextMenuStrip();
        foreach (var d in Etiketler.Durumlar())
        {
            var oge = new ToolStripMenuItem(d.Etiket) { Checked = d.Deger == satir.DurumDeger, Tag = d.Deger };
            oge.Click += async (_, _) => await DurumDegistirAsync(satir, d.Deger);
            menu.Items.Add(oge);
        }
        menu.Closed += (_, _) => menu.Dispose();
        menu.Show(Cursor.Position);
        return Task.CompletedTask;
    }

    private async Task DurumDegistirAsync(IlanSatiri satir, IlanDurumu durum)
    {
        if (satir.DurumDeger == durum) return;
        var basarili = await GuvenliCalistirAsync(() =>
            Baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.DurumDegistirAsync(satir.Id, durum, ct)));
        if (basarili) await YenileAsync();
    }

    /// <summary>Satıra sağ tıklayınca: Düzenle, Fotoğraflar, İlan linkini kopyala, Sil.</summary>
    private void SagTikMenusu(object? sender, PopupMenuShowingEventArgs e)
    {
        if (e.MenuType != GridMenuType.Row || e.HitInfo.RowHandle < 0) return;
        _view.FocusedRowHandle = e.HitInfo.RowHandle;
        var menu = new ContextMenuStrip();
        void Oge(string metin, Func<Task> eylem) => menu.Items.Add(metin, null, async (_, _) => await eylem());
        Oge("Düzenle", DuzenleAsync);
        Oge("Fotoğraflar…", FotograflarAsync);
        Oge("İlan linkini kopyala", LinkKopyalaAsync);
        menu.Items.Add(new ToolStripSeparator());
        Oge("Sil", SilAsync);
        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(_grid, e.Point);
    }

    private async Task FotograflarAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        using var f = new IlanFotograflariFormu(Baglam, satir.Id, satir.Baslik);
        f.ShowDialog(FindForm());
        if (f.Degisti) await YenileAsync();
    }

    private Task LinkKopyalaAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return Task.CompletedTask;
        try
        {
            var adres = Baglam.Tercihler.IlanAdresi(satir.Kod);
            Clipboard.SetText(adres);
            Mesajlar.Bilgi($"İlan linki panoya kopyalandı:{Environment.NewLine}{adres}");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Mesajlar.Uyari("Pano şu anda kullanılamıyor, tekrar deneyin.");
        }
        return Task.CompletedTask;
    }
}
