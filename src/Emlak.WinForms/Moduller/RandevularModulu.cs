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

/// <summary>Randevular: bekleyen talepler / onaylı randevular / geçmiş sekmeleri, tarih filtresi, bekleyenleri onayla/reddet, iptal, elle ekle ve çakışma uyarısı.</summary>
public sealed class RandevularModulu : ModulKontrolu
{
    private sealed class Sekme
    {
        public required GridControl Grid { get; init; }
        public required GridView View { get; init; }
    }

    private readonly SegmentSecici _segment = new("Bekleyen talepler", "Onaylı randevular", "Geçmiş");
    private readonly Sekme[] _sekmeler; // _segment ile aynı sırada
    private readonly Sekme _bekleyen;
    private readonly Sekme _onayli;
    private readonly Sekme _gecmis;
    private readonly CheckEdit _tarihFiltresiAktif = new() { Text = "Tarih:" };
    private readonly DateEdit _tarih = new();
    private readonly SimpleButton _cevir;
    private readonly LabelControl _uyari = new() { Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private int _yuklemeSurumu;   // eski (geç gelen) yükleme yenisini ezmesin
    private int? _hedefId;        // RandevuyaGitAsync ile istenen, bir sonraki yüklemede odaklanacak kayıt
    private bool _filtreSessiz;   // tarih süzgeci koddan değişirken ayrıca yükleme başlamasın
    private readonly System.Windows.Forms.Timer _kalanSayaci = new() { Interval = 60_000 };

    public RandevularModulu(UygulamaBaglami baglam) : base(baglam, "Randevular")
    {
        // Bekleyen talepler ve onaylı randevular ayrı sekmelerde; reddedilen/iptal edilenler geçmişte.
        _bekleyen = SekmeOlustur("Bekleyen randevu talebi yok.", onayli: false);
        _onayli = SekmeOlustur("Onaylı randevu yok.", onayli: true);
        _gecmis = SekmeOlustur("Reddedilen veya iptal edilen randevu yok.", onayli: false);
        _sekmeler = new[] { _bekleyen, _onayli, _gecmis };

        var liste = new KartPaneli(ic: 6) { Dock = DockStyle.Fill };
        foreach (var s in _sekmeler) liste.Controls.Add(s.Grid);
        _segment.SeciliDegisti += (_, _) => SekmeyiGoster();
        SekmeyiGoster();

        _segment.Dock = DockStyle.Left;
        var sekmeSatiri = new Panel { Dock = DockStyle.Top, Height = _segment.Height + LogicalToDeviceUnits(12), BackColor = Color.Transparent };
        sekmeSatiri.Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(12));
        sekmeSatiri.Controls.Add(_segment);

        var arac = UiYardimcisi.AracCubugu(
            ("Onayla", OnaylaAsync),
            ("Reddet", ReddetAsync),
            ("İptal et", IptalAsync),
            ("Detay", DetayAsync),
            ("Müşteriye çevir", MusteriyeCevirAsync),
            ("Elle randevu ekle", EkleAsync),
            ("Yenile", YenileAsync));
        var akis = UiYardimcisi.AkisPaneli(arac);
        _cevir = akis.Controls.OfType<SimpleButton>().First(d => d.Text == "Müşteriye çevir");
        foreach (var s in _sekmeler)
        {
            UiYardimcisi.SatirCiftTiklama(s.View, DetayAsync);
            s.View.FocusedRowChanged += (_, _) => CevirDugmesiniGuncelle();
        }
        _segment.SeciliDegisti += (_, _) => CevirDugmesiniGuncelle();
        _tarihFiltresiAktif.Margin = new Padding(12, 7, 0, 0);
        _tarihFiltresiAktif.CheckedChanged += async (_, _) => { if (!_filtreSessiz) await YenileAsync(); };
        _tarih.DateTime = DateTime.Today;
        _tarih.Width = LogicalToDeviceUnits(120);
        _tarih.Margin = new Padding(0, 5, 0, 0);
        _tarih.EditValueChanged += async (_, _) => { if (_tarihFiltresiAktif.Checked) await YenileAsync(); };
        akis.Controls.Add(_tarihFiltresiAktif);
        akis.Controls.Add(_tarih);

        _uyari.Appearance.ForeColor = Tasarim.Tehlike;
        _uyari.Padding = new Padding(0, LogicalToDeviceUnits(8), 0, 0);
        IcerikAlani.Controls.Add(liste);
        IcerikAlani.Controls.Add(_uyari);
        IcerikAlani.Controls.Add(sekmeSatiri);
        IcerikAlani.Controls.Add(arac);
        liste.BringToFront();

        // "2 gün 3 saat kaldı" metinleri dakikada bir tazelenir.
        _kalanSayaci.Tick += (_, _) => { if (Visible) _onayli.View.RefreshData(); };
        _kalanSayaci.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _kalanSayaci.Dispose();
        base.Dispose(disposing);
    }

    private Sekme SekmeOlustur(string bosMetin, bool onayli)
    {
        var grid = UiYardimcisi.GridOlustur(out var view);
        UiYardimcisi.GizliIdKolonu(view);
        var bas = UiYardimcisi.TarihKolonu(view, nameof(RandevuSatiri.Baslangic), "Tarih / saat", "dd.MM.yyyy HH:mm", 120);
        UiYardimcisi.TarihKolonu(view, nameof(RandevuSatiri.Bitis), "Bitiş", "HH:mm", 60);
        if (onayli) UiYardimcisi.Kolon(view, nameof(RandevuSatiri.Kalan), "Kalan süre", 130);
        UiYardimcisi.Kolon(view, nameof(RandevuSatiri.IlanBaslik), "İlan", 260);
        UiYardimcisi.Kolon(view, nameof(RandevuSatiri.TalepEden), "Talep eden", 140);
        UiYardimcisi.Kolon(view, nameof(RandevuSatiri.Telefon), "Telefon", 110);
        UiYardimcisi.Kolon(view, nameof(RandevuSatiri.Durum), "Durum", 85);
        UiYardimcisi.Kolon(view, nameof(RandevuSatiri.Uyari), "Uyarı", 70);
        UiYardimcisi.Kolon(view, nameof(RandevuSatiri.Not), "Not", 200);
        UiYardimcisi.KayitSayisiGoster(view, bas);
        UiYardimcisi.BosDurum(view, () => _tarihFiltresiAktif.Checked ? $"{_tarih.DateTime:dd.MM.yyyy} tarihinde kayıt yok." : bosMetin, Tasarim.IkTakvim);
        view.SortInfo.Add(bas, DevExpress.Data.ColumnSortOrder.Ascending);

        UiYardimcisi.SatirRengi<RandevuSatiri>(view, r => r.DurumDeger switch
        {
            RandevuDurumu.Bekliyor when !r.SuresiGecti => UiYardimcisi.DurumSari,
            RandevuDurumu.Onaylandi => UiYardimcisi.DurumYesil,
            _ => UiYardimcisi.DurumGri
        });
        view.RowCellStyle += (_, e) =>
        {
            if (e.RowHandle >= 0 && e.Column.FieldName == nameof(RandevuSatiri.Uyari)
                && view.GetRow(e.RowHandle) is RandevuSatiri { Uyari.Length: > 0 })
            {
                e.Appearance.ForeColor = Tasarim.Tehlike;
                e.Appearance.Font = Tasarim.Font(10f, FontStyle.Bold);
            }
        };

        return new Sekme { Grid = grid, View = view };
    }

    private Sekme AktifSekme => _sekmeler[_segment.SeciliIndeks];

    private void SekmeyiGoster()
    {
        foreach (var s in _sekmeler) s.Grid.Visible = ReferenceEquals(s, AktifSekme);
    }

    private RandevuSatiri? Secili => UiYardimcisi.Secili<RandevuSatiri>(AktifSekme.View);

    /// <summary>
    /// Bildirimden gelinen randevuyu gösterir: ilgili sekmeyi açar, tarih süzgecini kapatır, listeyi yeniler ve satıra odaklanır.
    /// Randevunun durumu bu arada değiştiyse bulunduğu sekmeye geçilir. id null ise yalnızca sekme açılır.
    /// </summary>
    public async Task RandevuyaGitAsync(int? id, bool onayli)
    {
        _filtreSessiz = true;
        try { _tarihFiltresiAktif.Checked = false; }
        finally { _filtreSessiz = false; }
        _segment.SeciliIndeks = Array.IndexOf(_sekmeler, onayli ? _onayli : _bekleyen);
        _hedefId = id;
        await YenileAsync();
    }

    private void HedefeOdaklan(int id)
    {
        var sekme = _sekmeler.FirstOrDefault(s => s.Grid.DataSource is List<RandevuSatiri> l && l.Any(r => r.Id == id));
        if (sekme is null) return; // randevu silinmiş: açık sekme olduğu gibi kalır
        _segment.SeciliIndeks = Array.IndexOf(_sekmeler, sekme);
        sekme.Grid.ForceInitialize(); // sekme ilk kez açılıyorsa satırlar henüz hazır olmayabilir
        sekme.View.ApplyFindFilter("");
        UiYardimcisi.IdyeOdaklan(sekme.View, id);
        sekme.View.MakeRowVisible(sekme.View.FocusedRowHandle);
    }

    protected override async Task VeriYukleAsync()
    {
        var surum = ++_yuklemeSurumu;
        DateOnly? tarih = _tarihFiltresiAktif.Checked ? DateOnly.FromDateTime(_tarih.DateTime) : null;

        var randevular = await Baglam.Servisler.CalistirAsync((k, ct) => k.Randevular.ListeleAsync(null, tarih, ct));
        if (surum != _yuklemeSurumu) return; // bu arada daha yeni bir yükleme başladı
        var odak = Secili?.Id;
        var satirlar = randevular.Select(r => new RandevuSatiri(r.ToDto())).ToList();
        var cakisan = RandevuCakismaBulucu.Isaretle(satirlar);
        _uyari.Text = cakisan > 0
            ? $"Uyarı: {cakisan} randevunun saati başka bir bekleyen/onaylı randevuyla çakışıyor. Birini reddedin veya iptal edin."
            : "";

        var bekleyenler = satirlar.Where(r => r.Bekliyor).ToList();
        var onaylilar = satirlar.Where(r => r.DurumDeger == RandevuDurumu.Onaylandi).ToList();
        var digerleri = satirlar.Where(r => !r.Bekliyor && r.DurumDeger != RandevuDurumu.Onaylandi).ToList();
        _bekleyen.Grid.DataSource = bekleyenler;
        _onayli.Grid.DataSource = onaylilar;
        _gecmis.Grid.DataSource = digerleri;
        _segment.MetinAyarla(0, $"Bekleyen talepler ({bekleyenler.Count})");
        _segment.MetinAyarla(1, $"Onaylı randevular ({onaylilar.Count})");
        _segment.MetinAyarla(2, $"Geçmiş ({digerleri.Count})");
        if (_hedefId is { } hedef)
        {
            _hedefId = null;
            HedefeOdaklan(hedef);
        }
        else UiYardimcisi.IdyeOdaklan(AktifSekme.View, odak);
        CevirDugmesiniGuncelle();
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

    /// <summary>Düğme yalnızca talep eden kişi kayıtlı müşteri değilse görünür.</summary>
    private void CevirDugmesiniGuncelle() => _cevir.Visible = Secili is { MusteriKayitli: false };

    private async Task DetayAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        using var f = new RandevuDetayFormu(Baglam, satir);
        f.ShowDialog(FindForm());
        if (f.Degisti) await YenileAsync();
    }

    private async Task MusteriyeCevirAsync()
    {
        if (SeciliyiZorunluKil() is not { } satir) return;
        var sonuc = await GuvenliGetirAsync(() => Baglam.Servisler.CalistirAsync((k, ct) => k.Randevular.MusteriyeCevirAsync(satir.Id, ct)));
        if (sonuc is null) return;
        Mesajlar.Bilgi(RandevuDetayFormu.CevirmeMetni(sonuc));
        await YenileAsync();
    }

    private async Task EkleAsync()
    {
        using var f = new RandevuEkleFormu(Baglam, new RandevuEklemeModeli());
        if (f.ShowDialog(FindForm()) == DialogResult.OK) await YenileAsync();
    }
}
