using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using Emlak.Data;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Formlar;

/// <summary>Satışı ya da kiralamayı kapatır: alıcı/kiracı, son fiyat, komisyon ve tarih. Kaydedince ilan Satıldı/Kiralandı olur.</summary>
public sealed class SatisKapatFormu : KayitDuzenleFormu<SatisKapatmaModeli>
{
    private readonly LookUpEdit _musteri = new();
    private readonly TextEdit _ad = new();
    private readonly TextEdit _telefon = new();
    private readonly SpinEdit _sonFiyat = ParaKutusu();
    private readonly SpinEdit _komisyon = ParaKutusu();
    private readonly DateEdit _tarih = new();
    private readonly MemoEdit _not = new();
    private readonly bool _durumSecenegi;
    private List<Musteri> _musteriler = new();
    private bool _dolduruluyor;

    /// <param name="durumSecenegi">true ise kayıt girmeden yalnızca durumu değiştirme düğmesi de gösterilir.</param>
    public SatisKapatFormu(UygulamaBaglami baglam, SatisKapatmaModeli model, bool durumSecenegi)
        : base(baglam, model, (model.Tur == IlanTuru.Satilik ? "Satışı kapat - " : "Kiralamayı kapat - ") + model.IlanBaslik)
    {
        _durumSecenegi = durumSecenegi;
        ClientSize = Tasarim.Olcek(new Size(600, durumSecenegi ? 510 : 460));
    }

    /// <summary>Kullanıcı satış bilgisi girmeden yalnızca ilanın durumunu değiştirmeyi seçti.</summary>
    public bool YalnizcaDurum { get; private set; }

    private static SpinEdit ParaKutusu()
    {
        var k = new SpinEdit();
        k.Properties.MinValue = 0;
        k.Properties.MaxValue = 1_000_000_000_000m;
        k.Properties.Increment = 1000;
        k.Properties.IsFloatValue = false;
        foreach (var b in new[] { k.Properties.DisplayFormat, k.Properties.EditFormat })
        {
            b.FormatType = DevExpress.Utils.FormatType.Numeric;
            b.FormatString = "N0";
        }
        return k;
    }

    protected override void AlanlariOlustur()
    {
        var alici = Model.Tur == IlanTuru.Satilik ? "Alıcı" : "Kiracı";
        _musteri.Properties.DisplayMember = nameof(Secenek<int>.Etiket);
        _musteri.Properties.ValueMember = nameof(Secenek<int>.Deger);
        _musteri.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek<int>.Etiket), ""));
        _musteri.Properties.ShowHeader = false;
        _musteri.Properties.NullText = "(Kayıtlı müşteri değil)";
        _musteri.EditValueChanged += (_, _) => MusteridenDoldur();
        _sonFiyat.EditValueChanged += (_, _) =>
        {
            if (_dolduruluyor) return;
            Model.SonFiyat = _sonFiyat.Value;
            KomisyonuYaz();
        };
        _komisyon.EditValueChanged += (_, _) => { if (!_dolduruluyor) Model.KomisyonGir(_komisyon.Value); };

        Ekle("Müşteri", _musteri);
        Ekle($"{alici} adı *", _ad);
        Ekle("Telefon", _telefon);
        Ekle(Model.Tur == IlanTuru.Satilik ? "Son fiyat (₺) *" : "Aylık kira (₺) *", _sonFiyat);
        Ekle(Model.Tur == IlanTuru.Satilik ? "Komisyon (₺), öneri %2" : "Komisyon (₺), öneri 1 kira", _komisyon);
        Ekle("Tarih *", _tarih);
        var notOgesi = Ekle("Not", _not);
        notOgesi.SizeConstraintsType = SizeConstraintsType.Custom;
        notOgesi.MinSize = Tasarim.Olcek(new Size(100, 60));
        notOgesi.MaxSize = Tasarim.Olcek(new Size(0, 90));
        if (_durumSecenegi)
        {
            var yalniz = UiYardimcisi.Dugme("Bilgi girmeden yalnızca durumu değiştir", YalnizcaDurumAsync, 320);
            var oge = Ekle(" ", yalniz);
            oge.TextVisible = false;
        }

        Dogrulama.SetValidationRule(_ad, Kurallar.Gerekli($"{alici} adı gerekli."));
        Dogrulama.SetValidationRule(_sonFiyat, Kurallar.Pozitif("Son fiyat 0'dan büyük olmalı."));
        Dogrulama.SetValidationRule(_tarih, new KosulKurali("Tarih seçin.", v => v is DateTime));
    }

    private Task YalnizcaDurumAsync()
    {
        YalnizcaDurum = true;
        DialogResult = DialogResult.OK;
        Close();
        return Task.CompletedTask;
    }

    protected override async Task HazirlikAsync()
    {
        _musteriler = await Baglam.Servisler.CalistirAsync((k, ct) => k.Musteriler.ListeleAsync(null, ct));
        var liste = new List<Secenek<int>> { new("(Kayıtlı müşteri değil)", 0) };
        liste.AddRange(_musteriler.Select(m => new Secenek<int>(m.AdSoyad, m.Id)));
        _musteri.Properties.DataSource = liste;
    }

    /// <summary>Müşteri seçilince ad ve telefon ondan alınır.</summary>
    private void MusteridenDoldur()
    {
        if (_musteri.EditValue is not int id || _musteriler.FirstOrDefault(x => x.Id == id) is not { } m) return;
        _ad.Text = m.AdSoyad;
        _telefon.Text = m.Telefon ?? "";
    }

    private void KomisyonuYaz()
    {
        _dolduruluyor = true;
        try { _komisyon.Value = Model.Komisyon; }
        finally { _dolduruluyor = false; }
    }

    protected override void ModeldenDoldur()
    {
        _dolduruluyor = true;
        try { _sonFiyat.Value = Model.SonFiyat; }
        finally { _dolduruluyor = false; }
        KomisyonuYaz();
        _tarih.DateTime = Model.Tarih.ToDateTime(TimeOnly.MinValue);
        _tarih.Properties.MaxValue = DateTime.Today;
    }

    protected override void ModeleAktar()
    {
        Model.MusteriId = _musteri.EditValue is int m && m > 0 ? m : null;
        Model.AliciAd = _ad.Text;
        Model.AliciTelefon = _telefon.Text;
        if (Model.SonFiyat != _sonFiyat.Value) Model.SonFiyat = _sonFiyat.Value;
        Model.KomisyonGir(_komisyon.Value);
        Model.Tarih = DateOnly.FromDateTime(_tarih.DateTime);
        Model.Not = _not.Text;
    }

    /// <summary>Açık randevular iptal edileceği için önce sorulur.</summary>
    protected override Task<bool> KayitOnayiAsync()
    {
        YalnizcaDurum = false; // "yalnızca durum" seçilip pencere kapatılmaktan vazgeçilmiş olabilir
        return IlanKapatma.OnaylaAsync(Baglam, Model.IlanId, KomisyonHesabi.KapanisDurumu(Model.Tur));
    }

    protected override Task KaydetAsync(SatisKapatmaModeli model, ServisKapsami kapsam, CancellationToken ct) =>
        kapsam.Satislar.KapatAsync(model.DtoOlustur(), ct);
}
