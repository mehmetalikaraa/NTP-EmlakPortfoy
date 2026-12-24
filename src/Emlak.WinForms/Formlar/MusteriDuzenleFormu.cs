using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using Emlak.Data;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Formlar;

/// <summary>Müşteri ve arama kriterleri düzenleme penceresi.</summary>
public sealed class MusteriDuzenleFormu : KayitDuzenleFormu<MusteriDuzenlemeModeli>
{
    private readonly TextEdit _ad = new();
    private readonly TextEdit _telefon = new();
    private readonly TextEdit _email = new();
    private readonly MemoEdit _not = new();
    private readonly ComboBoxEdit _tur = UiYardimcisi.SecenekKutusu(new List<Secenek<IlanTuru?>>
    {
        new("Fark etmez", null), new("Satılık", IlanTuru.Satilik), new("Kiralık", IlanTuru.Kiralik)
    });
    private readonly ComboBoxEdit _tip = UiYardimcisi.SecenekKutusu(
        Etiketler.Tipler().Select(t => new Secenek<IlanTipi?>(t.Etiket, t.Deger)).Prepend(new("Fark etmez", null)).ToList());
    private readonly TextEdit _minFiyat = new();
    private readonly TextEdit _maxFiyat = new();
    private readonly TextEdit _il = new();
    private readonly TextEdit _ilce = new();
    private readonly TextEdit _minOda = new();
    private readonly TextEdit _maxOda = new();
    private readonly TextEdit _minM2 = new();
    private readonly TextEdit _maxM2 = new();

    public MusteriDuzenleFormu(UygulamaBaglami baglam, MusteriDuzenlemeModeli model)
        : base(baglam, model, model.YeniKayit ? "Yeni müşteri" : "Müşteriyi düzenle")
    {
        this.BoyutAyarla(620, 670);
    }

    protected override void AlanlariOlustur()
    {
        Ekle("Ad soyad *", _ad);
        Ekle("Telefon", _telefon);
        Ekle("E-posta", _email);
        var not = Ekle("Not", _not);
        not.SizeConstraintsType = SizeConstraintsType.Custom;
        not.MinSize = LogicalToDeviceUnits(new Size(100, 70));
        not.MaxSize = LogicalToDeviceUnits(new Size(0, 110));

        Ekle("Aranan tür", _tur);
        Ekle("Aranan tip", _tip);
        Ekle("En düşük fiyat (₺)", _minFiyat);
        Ekle("En yüksek fiyat (₺)", _maxFiyat);
        Ekle("İl", _il);
        Ekle("İlçe", _ilce);
        Ekle("En az oda (toplam)", _minOda);
        Ekle("En çok oda (toplam)", _maxOda);
        Ekle("En az m²", _minM2);
        Ekle("En çok m²", _maxM2);

        Dogrulama.SetValidationRule(_ad, Kurallar.Gerekli("Ad soyad gerekli."));
        Dogrulama.SetValidationRule(_email, Kurallar.Desen("E-posta geçersiz.", @"^[^@\s]+@[^@\s]+\.[^@\s]+$"));
    }

    protected override void ModeldenDoldur()
    {
        _ad.Text = Model.AdSoyad;
        _telefon.Text = Model.Telefon ?? "";
        _email.Text = Model.Email ?? "";
        _not.Text = Model.Not ?? "";
        UiYardimcisi.SecimAyarla(_tur, Model.ArananTur);
        UiYardimcisi.SecimAyarla(_tip, Model.ArananTip);
        _minFiyat.Text = Model.MinFiyat?.ToString("N0", Bicimlendirici.Tr) ?? "";
        _maxFiyat.Text = Model.MaxFiyat?.ToString("N0", Bicimlendirici.Tr) ?? "";
        _il.Text = Model.ArananIl ?? "";
        _ilce.Text = Model.ArananIlce ?? "";
        _minOda.Text = Model.MinOda?.ToString() ?? "";
        _maxOda.Text = Model.MaxOda?.ToString() ?? "";
        _minM2.Text = Model.MinM2?.ToString() ?? "";
        _maxM2.Text = Model.MaxM2?.ToString() ?? "";
    }

    protected override void ModeleAktar()
    {
        Model.AdSoyad = _ad.Text;
        Model.Telefon = _telefon.Text;
        Model.Email = _email.Text;
        Model.Not = _not.Text;
        Model.ArananTur = UiYardimcisi.SecimOku<IlanTuru?>(_tur);
        Model.ArananTip = UiYardimcisi.SecimOku<IlanTipi?>(_tip);
        Model.MinFiyat = GirdiAyristirici.Ondalik(_minFiyat.Text, "En düşük fiyat");
        Model.MaxFiyat = GirdiAyristirici.Ondalik(_maxFiyat.Text, "En yüksek fiyat");
        Model.ArananIl = _il.Text;
        Model.ArananIlce = _ilce.Text;
        Model.MinOda = TamsayiOku(_minOda, "En az oda");
        Model.MaxOda = TamsayiOku(_maxOda, "En çok oda");
        Model.MinM2 = TamsayiOku(_minM2, "En az m²");
        Model.MaxM2 = TamsayiOku(_maxM2, "En çok m²");
    }

    protected override async Task KaydetAsync(MusteriDuzenlemeModeli model, ServisKapsami kapsam, CancellationToken ct)
    {
        var dto = model.DtoOlustur();
        if (model.Id is { } id) await kapsam.Musteriler.GuncelleAsync(id, dto, ct);
        else await kapsam.Musteriler.OlusturAsync(dto, ct);
    }
}
