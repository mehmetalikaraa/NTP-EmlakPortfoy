using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Emlak.Data.Hatalar;
using Emlak.Data.Repositories;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Servisler;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Ai;

/// <summary>
/// "Fiyat ve performans" sekmesi: seçilen ilanı aynı ilçedeki/tipteki benzer ilanlarla karşılaştırır (ortalama, sapma %) ve
/// görüntülenme / favori / randevu sayılarından ilginin neden düşük olabileceğini söyler. Karar emlakçıya aittir.
/// Hesap yapay zekasızdır; "AI yorumu" düğmesi aynı rakamları öneri diliyle yorumlar.
/// </summary>
public sealed class IlanAnaliziSekmesi : XtraUserControl
{
    private readonly UygulamaBaglami _baglam;
    private readonly LookUpEdit _ilan = new();
    private readonly MemoEdit _sonuc = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    private readonly MemoEdit _aiYorum = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    private IlanAnalizi? _analiz;

    public IlanAnaliziSekmesi(UygulamaBaglami baglam)
    {
        _baglam = baglam;
        Dock = DockStyle.Fill;
        BackColor = Tasarim.Zemin;
        _ilan.Width = LogicalToDeviceUnits(420);

        _ilan.Properties.DisplayMember = nameof(Secenek<int>.Etiket);
        _ilan.Properties.ValueMember = nameof(Secenek<int>.Deger);
        _ilan.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek<int>.Etiket), "İlan"));
        _ilan.Properties.ShowHeader = false;
        _ilan.Properties.NullText = "İlan seçin…";
        _ilan.EditValueChanged += async (_, _) => await AnalizEtAsync();

        var ust = new FlowLayoutPanel { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(48), FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent };
        ust.Controls.Add(new LabelControl { Text = "İlan:", Margin = new Padding(0, 10, 8, 0), AutoSizeMode = LabelAutoSizeMode.Default });
        _ilan.Margin = new Padding(0, 4, 12, 0);
        ust.Controls.Add(_ilan);
        ust.Controls.Add(UiYardimcisi.Dugme("AI yorumu al", AiYorumAsync));

        _sonuc.Text = "Bir ilan seçin.";
        _sonuc.Properties.ReadOnly = true;
        _sonuc.Properties.WordWrap = true;
        _aiYorum.Properties.ReadOnly = true;
        _aiYorum.Properties.WordWrap = true;
        _sonuc.Properties.BorderStyle = _aiYorum.Properties.BorderStyle = BorderStyles.NoBorder;

        var sonucGrubu = new KartPaneli("Fiyat karşılaştırması ve ilgi durumu") { Dock = DockStyle.Fill };
        sonucGrubu.Controls.Add(_sonuc);
        var aiGrubu = new KartPaneli("AI yorumu") { Dock = DockStyle.Bottom, Height = LogicalToDeviceUnits(200) };
        aiGrubu.Controls.Add(_aiYorum);

        Controls.Add(sonucGrubu);
        Controls.Add(aiGrubu);
        Controls.Add(ust);
        sonucGrubu.BringToFront();
    }

    public async Task YukleAsync()
    {
        var onceki = _ilan.EditValue as int?;
        var ilanlar = await _baglam.Servisler.CalistirAsync((k, ct) =>
            IlanYukleyici.TumunuGetirAsync(k.Ilanlar, new IlanFiltre { Durum = IlanDurumu.Aktif }, ct));
        _ilan.Properties.DataSource = ilanlar
            .Select(i => new Secenek<int>($"{i.Baslik}  ({i.Ilce}, {i.Fiyat:N0} ₺)", i.Id)).ToList();
        if (onceki is { } id && ilanlar.Any(i => i.Id == id)) await AnalizEtAsync();
        else _ilan.EditValue = null;
    }

    private async Task AnalizEtAsync()
    {
        _aiYorum.Text = "";
        _analiz = null;
        if (_ilan.EditValue is not int id) { _sonuc.Text = "Bir ilan seçin."; return; }
        try
        {
            _analiz = await _baglam.Servisler.CalistirAsync((k, ct) => new IlanAnaliziServisi(k.Db).AnalizEtAsync(id, ct));
            _sonuc.Text = _analiz.Ozet;
        }
        catch (Exception e) { _baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); }
    }

    private async Task AiYorumAsync()
    {
        if (_analiz is null) { _baglam.Mesajlar.Bilgi("Önce bir ilan seçin."); return; }
        UseWaitCursor = true;
        try { _aiYorum.Text = (await _baglam.Ai.IlanAnaliziYorumlaAsync(_analiz)).Trim(); }
        catch (EmlakHatasi e) { _baglam.Mesajlar.Uyari(e.Message, "Yapay zeka"); }
        catch (Exception e) { _baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); }
        finally { UseWaitCursor = false; }
    }
}
