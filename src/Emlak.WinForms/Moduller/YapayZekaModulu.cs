using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.Data.Models;
using Emlak.Data.YapayZeka;
using Emlak.WinForms.Ai;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Moduller;

/// <summary>Yapay zeka asistanı: kayıtlara dayalı sohbet, müşteri eşleştirme (gerekçeli), ilan fiyat/performans analizi ve Türkçe cümleden ("Kadıköy'de 5 milyona kadar 3+1 satılık daire") kriter çıkarır, düzeltmeye izin verir ve uyan ilanları listeler.</summary>
public sealed class YapayZekaModulu : ModulKontrolu
{
    private readonly MemoEdit _sorgu = new() { Dock = DockStyle.Fill };
    private readonly KriterEditoru _kriterler = new();
    private readonly LabelControl _durum = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly LabelControl _sonucBilgisi = new() { Dock = DockStyle.Bottom, AutoSizeMode = LabelAutoSizeMode.Vertical };
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly SohbetSekmesi _sohbet;
    private readonly EslestirmeSekmesi _eslestirme;
    private readonly IlanAnaliziSekmesi _analiz;
    private readonly SegmentSecici _sekmeler = new("Sohbet", "Müşteri eşleştir", "Fiyat ve performans", "Doğal dille ara");
    private readonly Control[] _sayfalar;

    public YapayZekaModulu(UygulamaBaglami baglam) : base(baglam, "Yapay Zeka Asistanı")
    {
        _sohbet = new SohbetSekmesi(baglam);
        _eslestirme = new EslestirmeSekmesi(baglam);
        _analiz = new IlanAnaliziSekmesi(baglam);

        _sorgu.Properties.NullValuePrompt = "Örn. Kadıköy'de 6 milyona kadar 3+1 satılık daire, en az 120 m²";
        _sorgu.Properties.NullValuePromptShowForEmptyValue = true;

        var cikar = UiYardimcisi.Dugme("Çıkar ve ara", CikarVeAraAsync, birincil: true);
        var ara = UiYardimcisi.Dugme("Düzeltilenle ara", DuzeltilmisAraAsync);

        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = LogicalToDeviceUnits(48), FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent };
        dugmeler.Padding = new Padding(0, LogicalToDeviceUnits(10), 0, 0);
        dugmeler.Controls.Add(cikar);
        dugmeler.Controls.Add(ara);

        var solUst = new KartPaneli("İstediğiniz ilanı yazın") { Dock = DockStyle.Fill };
        solUst.Controls.Add(_sorgu);
        solUst.Controls.Add(dugmeler);
        _sorgu.BringToFront();

        var sagUst = new KartPaneli("Çıkarılan kriterler (düzenleyebilirsiniz)") { Dock = DockStyle.Fill };
        sagUst.Controls.Add(_kriterler);

        var ust = new TableLayoutPanel { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(350), ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent };
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        ust.Controls.Add(solUst, 0, 0);
        ust.Controls.Add(sagUst, 1, 0);

        _grid = UiYardimcisi.GridOlustur(out _view);
        UiYardimcisi.GizliIdKolonu(_view);
        var baslik = UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Baslik), "İlan", 280);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Tur), "Tür", 70);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Tip), "Tip", 70);
        UiYardimcisi.ParaKolonu(_view, nameof(IlanSatiri.Fiyat), "Fiyat (₺)", 110);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.Konum), "Konum", 200);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.OdaSayisi), "Oda", 55);
        UiYardimcisi.Kolon(_view, nameof(IlanSatiri.M2), "m²", 60);
        UiYardimcisi.KayitSayisiGoster(_view, baslik);
        UiYardimcisi.BosDurum(_view, "Kriterlere uyan aktif ilan yok. Kriterleri gevşetip tekrar deneyin.", Tasarim.IkEv);

        _durum.Text = baglam.Ai.DurumMetni;
        _durum.Appearance.ForeColor = baglam.Ai.Etkin ? Tasarim.Yesil : Tasarim.Uyari;

        // Sekmeler: sohbet + müşteri eşleştirme + ilan fiyat/performans analizi + doğal dil araması; yalnızca seçilen sayfa görünür.
        var sonuclar = new KartPaneli(ic: 6) { Dock = DockStyle.Fill };
        sonuclar.Controls.Add(_grid);
        var aramaSayfasi = new Panel { Dock = DockStyle.Fill, BackColor = Tasarim.Zemin };
        aramaSayfasi.Controls.Add(sonuclar);
        aramaSayfasi.Controls.Add(_sonucBilgisi);
        aramaSayfasi.Controls.Add(ust);
        sonuclar.BringToFront();

        _sayfalar = new Control[] { _sohbet, _eslestirme, _analiz, aramaSayfasi };
        _sekmeler.SeciliDegisti += (_, _) => SayfayiGoster();
        SayfayiGoster();

        _sekmeler.Dock = DockStyle.Left;
        var sekmeSatiri = new Panel { Dock = DockStyle.Top, Height = _sekmeler.Height + LogicalToDeviceUnits(12), BackColor = Color.Transparent };
        sekmeSatiri.Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(12));
        sekmeSatiri.Controls.Add(_sekmeler);

        var orta = new Panel { Dock = DockStyle.Fill, BackColor = Tasarim.Zemin };
        orta.Controls.AddRange(_sayfalar);
        orta.Controls.Add(sekmeSatiri);

        _durum.Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(8));
        IcerikAlani.Controls.Add(orta);
        IcerikAlani.Controls.Add(_durum);
        orta.BringToFront();
    }

    private void SayfayiGoster()
    {
        for (int i = 0; i < _sayfalar.Length; i++) _sayfalar[i].Visible = i == _sekmeler.SeciliIndeks;
    }

    protected override async Task VeriYukleAsync()
    {
        _durum.Text = Baglam.Ai.DurumMetni;
        await _eslestirme.YukleAsync();
        await _analiz.YukleAsync();
    }

    private async Task CikarVeAraAsync()
    {
        var metin = _sorgu.Text.Trim();
        if (metin.Length == 0)
        {
            Mesajlar.Bilgi("Aramak istediğiniz ilanı bir cümleyle anlatın.");
            return;
        }

        AramaKriterleri? kriter = null;
        var cikarildi = await GuvenliCalistirAsync(async () => kriter = await Baglam.Ai.KriterCikarAsync(metin));
        if (!cikarildi || kriter is null) return;

        _kriterler.Goster(kriter);
        await AraAsync(kriter);
    }

    private async Task DuzeltilmisAraAsync()
    {
        AramaKriterleri kriter;
        try { kriter = _kriterler.Oku(); }
        catch (FormHatasi e)
        {
            Mesajlar.Uyari(e.Message, "Geçersiz bilgi");
            return;
        }
        await AraAsync(kriter);
    }

    private async Task AraAsync(AramaKriterleri kriter)
    {
        var filtre = AiEntegrasyonu.FiltreOlustur(kriter);
        List<Ilan> ilanlar = new();
        var basarili = await GuvenliCalistirAsync(async () =>
        {
            var tumu = await Baglam.Servisler.CalistirAsync((k, ct) => IlanYukleyici.TumunuGetirAsync(k.Ilanlar, filtre, ct));
            ilanlar = tumu.Where(i => AiEntegrasyonu.OdaVeM2Uyar(kriter, i)).ToList();
        });
        if (!basarili) return;

        _grid.DataSource = IlanSatiri.Listele(ilanlar);
        _sonucBilgisi.Text = ilanlar.Count == 0
            ? ""
            : $"{ilanlar.Count} aktif ilan bulundu.";
    }
}
