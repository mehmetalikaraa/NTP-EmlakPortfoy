using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Ai;

/// <summary>
/// "Müşteri eşleştir" sekmesi: seçilen müşteriye en uygun ilanları uyum puanıyla ve nedenleriyle (neden uygun, neyi eksik) listeler.
/// Neden metinleri kural tabanlıdır (anahtar gerekmez); seçili satır için isteğe bağlı olarak yapay zeka müşteriye söylenecek gerekçeyi yazar.
/// </summary>
public sealed class EslestirmeSekmesi : XtraUserControl
{
    private readonly UygulamaBaglami _baglam;
    private readonly LookUpEdit _musteri = new();
    private readonly GridControl _grid;
    private readonly GridView _view;
    private readonly MemoEdit _detay = new() { Dock = DockStyle.Fill, BackColor = Color.White };
    private Musteri? _secili;

    public EslestirmeSekmesi(UygulamaBaglami baglam)
    {
        _baglam = baglam;
        Dock = DockStyle.Fill;
        BackColor = Tasarim.Zemin;
        _musteri.Width = LogicalToDeviceUnits(320);

        _musteri.Properties.DisplayMember = nameof(Secenek<int>.Etiket);
        _musteri.Properties.ValueMember = nameof(Secenek<int>.Deger);
        _musteri.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek<int>.Etiket), "Müşteri"));
        _musteri.Properties.ShowHeader = false;
        _musteri.Properties.NullText = "Müşteri seçin…";
        _musteri.EditValueChanged += async (_, _) => await EslestirAsync();

        var ust = new FlowLayoutPanel { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(48), FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent };
        ust.Controls.Add(new LabelControl { Text = "Müşteri:", Margin = new Padding(0, 10, 8, 0), AutoSizeMode = LabelAutoSizeMode.Default });
        _musteri.Margin = new Padding(0, 4, 12, 0);
        ust.Controls.Add(_musteri);
        ust.Controls.Add(UiYardimcisi.Dugme("AI ile müşteriye gerekçe yaz", AiGerekceAsync));

        _grid = UiYardimcisi.GridOlustur(out _view);
        _view.OptionsView.ShowGroupPanel = false;
        UiYardimcisi.GizliIdKolonu(_view);
        UiYardimcisi.YuzdeCubuguKolonu(_grid, _view, nameof(EslesmeSatiri.Uyum), "Uyum %", 120);
        UiYardimcisi.Kolon(_view, nameof(EslesmeSatiri.Baslik), "İlan", 240);
        UiYardimcisi.ParaKolonu(_view, nameof(EslesmeSatiri.Fiyat), "Fiyat (₺)", 110);
        UiYardimcisi.Kolon(_view, nameof(EslesmeSatiri.Konum), "Konum", 140);
        UiYardimcisi.Kolon(_view, nameof(EslesmeSatiri.Neden), "Neden uygun / eksik", 520);
        _view.SortInfo.Add(_view.Columns[nameof(EslesmeSatiri.Uyum)], DevExpress.Data.ColumnSortOrder.Descending);
        UiYardimcisi.BosDurum(_view, () => _secili is null
            ? "Uygun ilanları görmek için bir müşteri seçin."
            : "Bu müşterinin kriterlerine uyan aktif ilan yok.", Tasarim.IkKisiler);
        _grid.DataSource = new List<EslesmeSatiri>(); // boş durum metni ilk açılışta da görünsün
        _view.FocusedRowChanged += (_, _) => DetayiGoster();

        _detay.Properties.ReadOnly = true;
        _detay.Properties.WordWrap = true;
        _detay.Properties.BorderStyle = BorderStyles.NoBorder;
        var detayGrubu = new KartPaneli("Seçili ilan neden uygun?") { Dock = DockStyle.Bottom, Height = LogicalToDeviceUnits(180) };
        detayGrubu.Controls.Add(_detay);

        var liste = new KartPaneli(ic: 6) { Dock = DockStyle.Fill };
        liste.Controls.Add(_grid);

        Controls.Add(liste);
        Controls.Add(detayGrubu);
        Controls.Add(ust);
        liste.BringToFront();
    }

    public async Task YukleAsync()
    {
        var onceki = _musteri.EditValue as int?;
        var musteriler = await _baglam.Servisler.CalistirAsync((k, ct) => k.Musteriler.ListeleAsync(null, ct));
        _musteri.Properties.DataSource = musteriler.Select(m => new Secenek<int>(m.AdSoyad, m.Id)).ToList();
        if (onceki is { } id && musteriler.Any(m => m.Id == id)) await EslestirAsync();
        else _musteri.EditValue = null;
    }

    private async Task EslestirAsync()
    {
        _detay.Text = "";
        if (_musteri.EditValue is not int id)
        {
            _secili = null;
            _grid.DataSource = new List<EslesmeSatiri>();
            return;
        }
        try
        {
            var (musteri, eslesenler) = await _baglam.Servisler.CalistirAsync(async (k, ct) =>
            {
                var m = await k.Musteriler.GetirAsync(id, ct) ?? throw new KayitBulunamadiHatasi("Müşteri", id);
                var e = await k.Portfoy.EslesenIlanlarAsync(id, 1, ct);
                return (m, e);
            });
            _secili = musteri;
            _grid.DataSource = eslesenler.Select(e => new EslesmeSatiri(e, EslesmeAciklayici.Acikla(musteri, e.Ilan))).ToList();
            DetayiGoster();
        }
        catch (Exception e) { _baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); }
    }

    private void DetayiGoster()
    {
        if (UiYardimcisi.Secili<EslesmeSatiri>(_view) is not { } s) return;
        var satirlar = new List<string> { $"Uyum: %{s.Uyum}" };
        satirlar.AddRange(s.Nedenler.Olumlu.Select(o => "✔ " + o));
        satirlar.AddRange(s.Nedenler.Eksik.Select(o => "✖ " + o));
        _detay.Text = string.Join(Environment.NewLine, satirlar);
    }

    private async Task AiGerekceAsync()
    {
        if (_secili is null || UiYardimcisi.Secili<EslesmeSatiri>(_view) is not { } s)
        {
            _baglam.Mesajlar.Bilgi("Önce bir müşteri seçin ve listeden bir ilan seçin.");
            return;
        }
        UseWaitCursor = true;
        try
        {
            var metin = await _baglam.Ai.EslesmeGerekcesiUretAsync(_secili, s.Kaynak.Ilan, s.Uyum, s.Nedenler);
            using var f = new Formlar.MetinGosterFormu($"Gerekçe - {_secili.AdSoyad} / {s.Baslik}", metin.Trim());
            f.ShowDialog(FindForm());
        }
        catch (EmlakHatasi e) { _baglam.Mesajlar.Uyari(e.Message, "Yapay zeka"); }
        catch (Exception e) { _baglam.Mesajlar.Hata(HataCevirici.Cevir(e)); }
        finally { UseWaitCursor = false; }
    }

    /// <summary>Eşleşme satırı: uyum puanı + kural tabanlı nedenler.</summary>
    internal sealed class EslesmeSatiri : SatirModeli<EslesenIlan>
    {
        public EslesmeSatiri(EslesenIlan e, EslesmeNedenleri nedenler) : base(e.Ilan.Id, e)
        {
            Nedenler = nedenler;
            Baslik = e.Ilan.Baslik;
            Fiyat = e.Ilan.Fiyat;
            Konum = $"{e.Ilan.Il} / {e.Ilan.Ilce}";
            Uyum = e.Uyum;
            Neden = nedenler.Ozet;
        }

        public EslesmeNedenleri Nedenler { get; }
        public string Baslik { get; }
        public decimal Fiyat { get; }
        public string Konum { get; }
        public int Uyum { get; }
        public string Neden { get; }
    }
}
