using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraMap;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Servisler;
using Emlak.WinForms.Formlar;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Moduller;

/// <summary>
/// Harita: Türkiye haritası üzerinde tüm emlakçıların ilan iğneleri. Oturum açan emlakçının ilanları yeşil-mavi (teal),
/// diğer emlakçılarınkiler turuncu iğneyle gösterilir; başka emlakçının ilanında ipucu ve listede emlakçının adı/telefonu görünür. Emlakçı bir bölgeye yakınlaştıkça sağdaki liste yalnızca
/// haritada görünen ilanları gösterir. İğneye ya da satıra çift tıklamak ilan detayını açar.
/// </summary>
public sealed class HaritaModulu : ModulKontrolu
{
    private readonly MapControl _harita;
    private readonly MapItemStorage _igneler;
    private readonly Dictionary<MapItem, int> _igneIlanlari = new();
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly LabelControl _ozet = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical, Padding = Tasarim.Olcek(new Padding(4, 4, 4, 8)) };
    private readonly ComboBoxEdit _tur = UiYardimcisi.SecenekKutusu(Etiketler.TurFiltreleri());
    private readonly ComboBoxEdit _durum = UiYardimcisi.SecenekKutusu(Etiketler.DurumFiltreleri());
    private readonly System.Windows.Forms.Timer _gecikme = new() { Interval = 250 };
    private List<Ilan> _ilanlar = new();
    private static readonly Color BenimRengim = Tasarim.Birincil;
    private static readonly Color DigerRengi = Tasarim.Turuncu;
    private static readonly Image BenimIgnem = IgneCiz(BenimRengim);
    private static readonly Image DigerIgne = IgneCiz(DigerRengi);
    private int _konumsuzSayisi;

    public HaritaModulu(UygulamaBaglami baglam) : base(baglam, "Harita")
    {
        _harita = HaritaYardimcisi.Olustur(out _igneler, out var katman);
        _harita.MapItemClick += async (_, e) =>
        {
            if (e.Item is not null && _igneIlanlari.TryGetValue(e.Item, out var id)) await DetayAcAsync(id);
        };
        // Kaydırma/yakınlaştırma bitince (kısa gecikmeyle) görünen ilan listesi güncellenir.
        katman.ViewportChanged += (_, _) => GecikmeliGuncelle();
        _harita.Resize += (_, _) => GecikmeliGuncelle();
        _gecikme.Tick += (_, _) => { _gecikme.Stop(); GorunenleriListele(); };

        _grid = UiYardimcisi.GridOlustur(out _view);
        _view.OptionsView.ShowGroupPanel = false;
        _view.OptionsView.ShowAutoFilterRow = false;
        UiYardimcisi.GizliIdKolonu(_view);
        UiYardimcisi.Kolon(_view, nameof(HaritaSatiri.Baslik), "İlan", 200);
        UiYardimcisi.Kolon(_view, nameof(HaritaSatiri.Yer), "Konum", 120);
        UiYardimcisi.ParaKolonu(_view, nameof(HaritaSatiri.Fiyat), "Fiyat (₺)", 95);
        UiYardimcisi.Kolon(_view, nameof(HaritaSatiri.Emlakci), "Emlakçı", 150);
        UiYardimcisi.SatirRengi<HaritaSatiri>(_view, s => s.Benim ? Tasarim.YeniSatir : (Color?)null);
        UiYardimcisi.BosDurum(_view, "Haritanın bu bölümünde ilan yok.", Tasarim.IkKonum);
        UiYardimcisi.SatirCiftTiklama(_view, async () =>
        {
            if (UiYardimcisi.Secili<HaritaSatiri>(_view) is { } s) await DetayAcAsync(s.Id);
        });
        // Listede bir satır seçilince harita o ilana kayar (yakınlık değişmez).
        _view.RowClick += (_, e) =>
        {
            if (_view.GetRow(e.RowHandle) is HaritaSatiri s) _harita.CenterPoint = new GeoPoint(s.Enlem, s.Boylam);
        };

        var sag = new PanelControl { Dock = DockStyle.Fill, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        sag.Controls.Add(_grid);
        sag.Controls.Add(_ozet);
        _grid.BringToFront();

        var bolme = new SplitContainerControl { Dock = DockStyle.Fill, FixedPanel = SplitFixedPanel.Panel2, SplitterPosition = Tasarim.Olcek(440) };
        bolme.Panel1.Controls.Add(_harita);
        bolme.Panel2.Controls.Add(sag);
        bolme.Panel2.Padding = Tasarim.Olcek(new Padding(8, 0, 0, 0));

        var arac = UiYardimcisi.AracCubugu(("Türkiye'yi göster", TurkiyeyiGosterAsync), ("Yenile", YenileAsync));
        var akis = UiYardimcisi.AkisPaneli(arac);
        UiYardimcisi.SecimAyarla<IlanDurumu?>(_durum, IlanDurumu.Aktif);
        foreach (var (etiket, kutu) in new[] { ("Tür:", _tur), ("Durum:", _durum) })
        {
            akis.Controls.Add(new LabelControl { Text = etiket, Margin = Tasarim.Olcek(new Padding(12, 10, 4, 0)), AutoSizeMode = LabelAutoSizeMode.Default });
            kutu.Width = Tasarim.Olcek(120);
            kutu.Margin = Tasarim.Olcek(new Padding(0, 5, 0, 0));
            kutu.SelectedIndexChanged += async (_, _) => await YenileAsync();
            akis.Controls.Add(kutu);
        }

        var kart = new KartPaneli(ic: 8) { Dock = DockStyle.Fill };
        kart.Controls.Add(bolme);
        IcerikAlani.Controls.Add(kart);
        IcerikAlani.Controls.Add(arac);
        kart.BringToFront();
    }

    protected override async Task VeriYukleAsync()
    {
        var filtre = new IlanFiltre
        {
            Tur = UiYardimcisi.SecimOku<IlanTuru?>(_tur),
            Durum = UiYardimcisi.SecimOku<IlanDurumu?>(_durum)
        };
        var ilanlar = await Baglam.Servisler.CalistirAsync((k, ct) => IlanYukleyici.TumunuGetirAsync(k.Ilanlar, filtre, ct));
        _ilanlar = ilanlar.Where(i => i.Enlem is not null && i.Boylam is not null).ToList();
        _konumsuzSayisi = ilanlar.Count - _ilanlar.Count;

        _igneIlanlari.Clear();
        _igneler.Items.Clear();
        foreach (var i in _ilanlar)
        {
            var benim = Baglam.BenimMi(i);
            var igne = new MapPushpin { Location = new GeoPoint(i.Enlem!.Value, i.Boylam!.Value), Image = benim ? BenimIgnem : DigerIgne };
            igne.Attributes.Add(new MapItemAttribute
            {
                Name = "Baslik",
                Type = typeof(string),
                Value = $"{i.Baslik}\n{Bicimlendirici.Para(i.Fiyat)} · {Etiketler.Tur(i.Tur)} · {i.Ilce} / {i.Il}\n"
                      + (benim ? "Sizin ilanınız" : "Emlakçı: " + EmlakciMetni(i))
            });
            _igneIlanlari[igne] = i.Id;
            _igneler.Items.Add(igne);
        }
        GorunenleriListele();
    }

    private void GecikmeliGuncelle()
    {
        _gecikme.Stop();
        _gecikme.Start();
    }

    /// <summary>Haritanın o an ekranda kalan dikdörtgenine düşen ilanları sağdaki listeye koyar.</summary>
    private void GorunenleriListele()
    {
        if (_harita.Width < 2 || _harita.Height < 2) return;
        var solUst = HaritaYardimcisi.EkrandanKonum(_harita, Point.Empty);
        var sagAlt = HaritaYardimcisi.EkrandanKonum(_harita, new Point(_harita.Width, _harita.Height));
        double kuzey = solUst.Latitude, guney = sagAlt.Latitude, bati = solUst.Longitude, dogu = sagAlt.Longitude;

        var gorunen = _ilanlar
            .Where(i => i.Enlem <= kuzey && i.Enlem >= guney && i.Boylam >= bati && i.Boylam <= dogu)
            .OrderBy(i => i.Il).ThenBy(i => i.Ilce).ThenBy(i => i.Fiyat)
            .Select(i => new HaritaSatiri(i.Id, i.Baslik, $"{i.Ilce} / {i.Il}", i.Fiyat, Baglam.BenimMi(i) ? "Siz" : EmlakciMetni(i), Baglam.BenimMi(i), i.Enlem!.Value, i.Boylam!.Value))
            .ToList();
        _grid.DataSource = gorunen;

        _ozet.Text = $"Haritada görünen: {gorunen.Count} ilan (toplam {_ilanlar.Count}, sizin: {gorunen.Count(s => s.Benim)})"
            + "\nYeşil-mavi iğneler sizin, turuncu iğneler diğer emlakçıların ilanları."
            + (_konumsuzSayisi > 0 ? $"\nKonumu girilmemiş {_konumsuzSayisi} ilan haritada yok; ilanı düzenleyip \"Haritada konum\" seçebilirsiniz." : "");
    }

    private Task TurkiyeyiGosterAsync()
    {
        _harita.ZoomLevel = HaritaYardimcisi.TurkiyeYakinligi;
        _harita.CenterPoint = new GeoPoint(KonumRehberi.TurkiyeEnlem, KonumRehberi.TurkiyeBoylam);
        return Task.CompletedTask;
    }

    private async Task DetayAcAsync(int ilanId)
    {
        using var f = new IlanDetayFormu(Baglam, ilanId);
        f.ShowDialog(FindForm());
        if (f.Degisti) await YenileAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _gecikme.Dispose();
        base.Dispose(disposing);
    }

    private static string EmlakciMetni(Ilan i) =>
        string.Join(" · ", new[] { i.Emlakci?.AdSoyad, i.Emlakci?.Telefon }.Where(s => !string.IsNullOrWhiteSpace(s))) is { Length: > 0 } m ? m : "-";

    /// <summary>Haritada kullanılan damla biçimli iğne görseli (sivri ucu konumu gösterir).</summary>
    private static Image IgneCiz(Color renk)
    {
        const int g = 22, y = 30;
        var bmp = new Bitmap(Tasarim.Olcek(g), Tasarim.Olcek(y));
        using var gr = Graphics.FromImage(bmp);
        gr.ScaleTransform(Tasarim.Olcek(1f), Tasarim.Olcek(1f)); // çizim %100 ölçülerle yapılır
        gr.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var yol = new System.Drawing.Drawing2D.GraphicsPath();
        yol.AddArc(1, 1, g - 2, g - 2, 135, 270);
        yol.AddLine(g - 1 - 3, g - 4, g / 2f, y - 1);
        yol.AddLine(g / 2f, y - 1, 4, g - 4);
        yol.CloseFigure();
        using var dolgu = new SolidBrush(renk);
        using var kenar = new Pen(Color.White, 1.5f);
        gr.FillPath(dolgu, yol);
        gr.DrawPath(kenar, yol);
        gr.FillEllipse(Brushes.White, g / 2f - 4, g / 2f - 4, 8, 8);
        return bmp;
    }

    private sealed record HaritaSatiri(int Id, string Baslik, string Yer, decimal Fiyat, string Emlakci, bool Benim, double Enlem, double Boylam);
}
