using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Emlak.WinForms.Formlar;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Moduller;

/// <summary>Randevular: durum/tarih filtresi, bekleyenleri onayla/reddet, iptal, elle ekle ve çakışma uyarısı.</summary>
public sealed class RandevularModulu : ModulKontrolu
{
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly ComboBoxEdit _durumFiltresi = UiYardimcisi.SecenekKutusu(Etiketler.RandevuDurumFiltreleri());
    private readonly CheckEdit _tarihFiltresiAktif = new() { Text = "Tarih:" };
    private readonly DateEdit _tarih = new();
    private readonly LabelControl _uyari = new() { Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.Vertical };

    public RandevularModulu(UygulamaBaglami baglam) : base(baglam, "Randevular")
    {
        _grid = UiYardimcisi.GridOlustur(out _view);
        UiYardimcisi.GizliIdKolonu(_view);
        var bas = UiYardimcisi.TarihKolonu(_view, nameof(RandevuSatiri.Baslangic), "Başlangıç", "dd.MM.yyyy HH:mm", 120);
        UiYardimcisi.TarihKolonu(_view, nameof(RandevuSatiri.Bitis), "Bitiş", "HH:mm", 60);
        UiYardimcisi.Kolon(_view, nameof(RandevuSatiri.IlanBaslik), "İlan", 260);
        UiYardimcisi.Kolon(_view, nameof(RandevuSatiri.TalepEden), "Talep eden", 140);
        UiYardimcisi.Kolon(_view, nameof(RandevuSatiri.Telefon), "Telefon", 110);
        UiYardimcisi.Kolon(_view, nameof(RandevuSatiri.Durum), "Durum", 85);
        UiYardimcisi.Kolon(_view, nameof(RandevuSatiri.Uyari), "Uyarı", 70);
        UiYardimcisi.Kolon(_view, nameof(RandevuSatiri.Not), "Not", 200);
        UiYardimcisi.KayitSayisiGoster(_view, bas);
        _view.SortInfo.Add(bas, DevExpress.Data.ColumnSortOrder.Ascending);

        UiYardimcisi.SatirRengi<RandevuSatiri>(_view, r => r.DurumDeger switch
        {
            RandevuDurumu.Bekliyor => UiYardimcisi.DurumSari,
            RandevuDurumu.Onaylandi => UiYardimcisi.DurumYesil,
            _ => UiYardimcisi.DurumGri
        });
        _view.RowCellStyle += (_, e) =>
        {
            if (e.RowHandle >= 0 && e.Column.FieldName == nameof(RandevuSatiri.Uyari)
                && _view.GetRow(e.RowHandle) is RandevuSatiri { Uyari.Length: > 0 })
            {
                e.Appearance.ForeColor = Color.FromArgb(185, 28, 28);
                e.Appearance.Font = new Font(e.Appearance.Font, FontStyle.Bold);
            }
        };

        var arac = UiYardimcisi.AracCubugu(
            ("Onayla", OnaylaAsync),
            ("Reddet", ReddetAsync),
            ("İptal et", IptalAsync),
            ("Elle randevu ekle", EkleAsync),
            ("Yenile", YenileAsync));
        var akis = UiYardimcisi.AkisPaneli(arac);
        _durumFiltresi.Width = 130;
        _durumFiltresi.Margin = new Padding(12, 5, 0, 0);
        _durumFiltresi.SelectedIndexChanged += async (_, _) => await YenileAsync();
        _tarihFiltresiAktif.Margin = new Padding(12, 7, 0, 0);
        _tarihFiltresiAktif.CheckedChanged += async (_, _) => await YenileAsync();
        _tarih.DateTime = DateTime.Today;
        _tarih.Width = 120;
        _tarih.Margin = new Padding(0, 5, 0, 0);
        _tarih.EditValueChanged += async (_, _) => { if (_tarihFiltresiAktif.Checked) await YenileAsync(); };
        akis.Controls.Add(new LabelControl { Text = "Durum:", Margin = new Padding(12, 10, 4, 0), AutoSizeMode = LabelAutoSizeMode.Default });
        akis.Controls.Add(_durumFiltresi);
        akis.Controls.Add(_tarihFiltresiAktif);
        akis.Controls.Add(_tarih);

        _uyari.Appearance.ForeColor = Color.FromArgb(185, 28, 28);
        IcerikAlani.Controls.Add(_grid);
        IcerikAlani.Controls.Add(_uyari);
        IcerikAlani.Controls.Add(arac);
        _grid.BringToFront();
    }

    private RandevuSatiri? Secili => UiYardimcisi.Secili<RandevuSatiri>(_view);

    protected override async Task VeriYukleAsync()
    {
        var odak = Secili?.Id;
        var durum = UiYardimcisi.SecimOku<RandevuDurumu?>(_durumFiltresi);
        DateOnly? tarih = _tarihFiltresiAktif.Checked ? DateOnly.FromDateTime(_tarih.DateTime) : null;

        var randevular = await Baglam.Servisler.CalistirAsync((k, ct) => k.Randevular.ListeleAsync(durum, tarih, ct));
        var satirlar = randevular.Select(r => new RandevuSatiri(r.ToDto())).ToList();
        var cakisan = RandevuCakismaBulucu.Isaretle(satirlar);
        _uyari.Text = cakisan > 0
            ? $"Uyarı: {cakisan} randevunun saati başka bir bekleyen/onaylı randevuyla çakışıyor. Birini reddedin veya iptal edin."
            : "";
        _grid.DataSource = satirlar;
        UiYardimcisi.IdyeOdaklan(_view, odak);
    }

    private RandevuSatiri? SeciliyiZorunluKil()
    {
        var s = Secili;
        if (s is null) Mesajlar.Bilgi("Önce listeden bir randevu seçin.");
        return s;
    }

    private async Task DurumIslemiAsync(Func<RandevuSatiri, bool> uygunMu, string uygunDegilMesaji,
        Func<Emlak.Data.ServisKapsami, int, CancellationToken, Task> islem, string? onay = null)
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        if (!uygunMu(satir)) { Mesajlar.Uyari(uygunDegilMesaji, "İşlem yapılamaz"); return; }
        if (onay is not null && !Mesajlar.Onay(onay)) return;
        var basarili = await GuvenliCalistirAsync(() => Baglam.Servisler.CalistirAsync((k, ct) => islem(k, satir.Id, ct)));
        if (basarili) await YenileAsync();
    }

    private Task OnaylaAsync() => DurumIslemiAsync(r => r.Bekliyor, "Yalnızca bekleyen randevular onaylanabilir.",
        (k, id, ct) => k.Randevular.OnaylaAsync(id, ct));

    private Task ReddetAsync() => DurumIslemiAsync(r => r.Bekliyor, "Yalnızca bekleyen randevular reddedilebilir.",
        (k, id, ct) => k.Randevular.ReddetAsync(id, ct), "Seçili randevu talebi reddedilsin mi?");

    private Task IptalAsync() => DurumIslemiAsync(r => r.IptalEdilebilir, "Yalnızca bekleyen veya onaylı randevular iptal edilebilir.",
        (k, id, ct) => k.Randevular.IptalAsync(id, ct), "Seçili randevu iptal edilsin mi?");

    private async Task EkleAsync()
    {
        using var f = new RandevuEkleFormu(Baglam, new RandevuEklemeModeli());
        if (f.ShowDialog(FindForm()) == DialogResult.OK) await YenileAsync();
    }
}
