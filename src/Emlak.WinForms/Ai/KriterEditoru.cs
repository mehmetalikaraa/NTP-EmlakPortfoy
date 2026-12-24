using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using Emlak.Data.YapayZeka;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Ai;

/// <summary>Yapay zekanın metinden çıkardığı arama kriterlerini gösterir ve kullanıcının düzeltmesine izin verir (LayoutControl).</summary>
public sealed class KriterEditoru : XtraUserControl
{
    private readonly ComboBoxEdit _tur = UiYardimcisi.SecenekKutusu(new List<Secenek<string?>>
    {
        new("Fark etmez", null), new("Satılık", "satilik"), new("Kiralık", "kiralik")
    });
    private readonly ComboBoxEdit _tip = UiYardimcisi.SecenekKutusu(new List<Secenek<string?>>
    {
        new("Fark etmez", null), new("Daire", "daire"), new("Villa", "villa"), new("Arsa", "arsa"), new("İşyeri", "isyeri")
    });
    private readonly TextEdit _il = new();
    private readonly TextEdit _ilce = new();
    private readonly TextEdit _minFiyat = new();
    private readonly TextEdit _maxFiyat = new();
    private readonly TextEdit _minOda = new();
    private readonly TextEdit _maxOda = new();
    private readonly TextEdit _minM2 = new();
    private readonly TextEdit _maxM2 = new();

    public KriterEditoru()
    {
        Dock = DockStyle.Fill;
        BackColor = Tasarim.Kart;
        var yerlesim = new LayoutControl { Dock = DockStyle.Fill, BackColor = Tasarim.Kart };
        yerlesim.BeginUpdate();
        yerlesim.AddItem("Tür", _tur);
        yerlesim.AddItem("Tip", _tip);
        yerlesim.AddItem("İl", _il);
        yerlesim.AddItem("İlçe", _ilce);
        yerlesim.AddItem("En düşük fiyat (₺)", _minFiyat);
        yerlesim.AddItem("En yüksek fiyat (₺)", _maxFiyat);
        yerlesim.AddItem("En az oda (toplam)", _minOda);
        yerlesim.AddItem("En çok oda (toplam)", _maxOda);
        yerlesim.AddItem("En az m²", _minM2);
        yerlesim.AddItem("En çok m²", _maxM2);
        yerlesim.EndUpdate();
        Controls.Add(yerlesim);
    }

    public void Goster(AramaKriterleri k)
    {
        UiYardimcisi.SecimAyarla<string?>(_tur, AiEntegrasyonu.Normallestir(k.Tur));
        UiYardimcisi.SecimAyarla<string?>(_tip, AiEntegrasyonu.Normallestir(k.Tip));
        _il.Text = k.Il ?? "";
        _ilce.Text = k.Ilce ?? "";
        _minFiyat.Text = k.MinFiyat?.ToString("N0", Bicimlendirici.Tr) ?? "";
        _maxFiyat.Text = k.MaxFiyat?.ToString("N0", Bicimlendirici.Tr) ?? "";
        _minOda.Text = k.MinOda?.ToString() ?? "";
        _maxOda.Text = k.MaxOda?.ToString() ?? "";
        _minM2.Text = k.MinM2?.ToString() ?? "";
        _maxM2.Text = k.MaxM2?.ToString() ?? "";
    }

    /// <summary>Editördeki (düzeltilmiş) değerlerden kriter üretir. Geçersiz sayıda FormHatasi fırlatır.</summary>
    public AramaKriterleri Oku() => AiEntegrasyonu.KriterOlustur(
        UiYardimcisi.SecimOku<string?>(_tur),
        GirdiAyristirici.Ondalik(_minFiyat.Text, "En düşük fiyat"),
        GirdiAyristirici.Ondalik(_maxFiyat.Text, "En yüksek fiyat"),
        _il.Text, _ilce.Text,
        GirdiAyristirici.Tamsayi(_minOda.Text, "En az oda"),
        GirdiAyristirici.Tamsayi(_maxOda.Text, "En çok oda"),
        GirdiAyristirici.Tamsayi(_minM2.Text, "En az m²"),
        GirdiAyristirici.Tamsayi(_maxM2.Text, "En çok m²"),
        UiYardimcisi.SecimOku<string?>(_tip));
}
