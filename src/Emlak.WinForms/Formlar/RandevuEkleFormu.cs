using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using Emlak.Data;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;

namespace Emlak.WinForms.Formlar;

/// <summary>Emlakçının elle randevu eklediği pencere (doğrudan "Onaylandı" olur; çakışma servis tarafından reddedilir).</summary>
public sealed class RandevuEkleFormu : KayitDuzenleFormu<RandevuEklemeModeli>
{
    private readonly LookUpEdit _ilan = new();
    private readonly LookUpEdit _musteri = new();
    private readonly TextEdit _ad = new();
    private readonly TextEdit _telefon = new();
    private readonly DateEdit _tarih = new();
    private readonly TimeEdit _saat = new();
    private readonly SpinEdit _sure = new();
    private readonly MemoEdit _not = new();
    private List<Musteri> _musteriler = new();

    public RandevuEkleFormu(UygulamaBaglami baglam, RandevuEklemeModeli model) : base(baglam, model, "Randevu ekle")
    {
        this.BoyutAyarla(600, 520);
    }

    private static void ListeAyarla(LookUpEdit kutu, string bosMetin)
    {
        kutu.Properties.DisplayMember = nameof(Secenek<int>.Etiket);
        kutu.Properties.ValueMember = nameof(Secenek<int>.Deger);
        kutu.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek<int>.Etiket), ""));
        kutu.Properties.ShowHeader = false;
        kutu.Properties.NullText = bosMetin;
    }

    protected override void AlanlariOlustur()
    {
        ListeAyarla(_ilan, "İlan seçin…");
        ListeAyarla(_musteri, "(Kayıtlı müşteri değil)");
        _musteri.EditValueChanged += (_, _) => MusteridenDoldur();

        _sure.Properties.MinValue = 5;
        _sure.Properties.MaxValue = 480;
        _sure.Properties.Increment = 15;
        _sure.Properties.IsFloatValue = false;

        Ekle("İlan *", _ilan);
        Ekle("Müşteri", _musteri);
        Ekle("Ad soyad *", _ad);
        Ekle("Telefon *", _telefon);
        Ekle("Tarih *", _tarih);
        Ekle("Saat *", _saat);
        Ekle("Süre (dakika)", _sure);
        var notOgesi = Ekle("Not", _not);
        notOgesi.SizeConstraintsType = SizeConstraintsType.Custom;
        notOgesi.MinSize = LogicalToDeviceUnits(new Size(100, 70));
        notOgesi.MaxSize = LogicalToDeviceUnits(new Size(0, 110));

        Dogrulama.SetValidationRule(_ilan, Kurallar.Gerekli("Bir ilan seçin."));
        Dogrulama.SetValidationRule(_ad, Kurallar.Gerekli("Ad gerekli."));
        Dogrulama.SetValidationRule(_telefon, Kurallar.Gerekli("Telefon gerekli."));
        Dogrulama.SetValidationRule(_tarih, new KosulKurali("Tarih seçin.", v => v is DateTime));
    }

    protected override async Task HazirlikAsync()
    {
        var (ilanlar, musteriler) = await Baglam.Servisler.CalistirAsync(async (k, ct) =>
        {
            var i = await IlanYukleyici.TumunuGetirAsync(k.Ilanlar, new IlanFiltre { Durum = IlanDurumu.Aktif, EmlakciId = k.AktifEmlakciId }, ct);
            var m = await k.Musteriler.ListeleAsync(null, ct);
            return (i, m);
        });
        _musteriler = musteriler;
        _ilan.Properties.DataSource = ilanlar.Select(i => new Secenek<int>(i.Baslik, i.Id)).ToList();
        var musteriListesi = new List<Secenek<int>> { new("(Kayıtlı müşteri değil)", 0) };
        musteriListesi.AddRange(musteriler.Select(m => new Secenek<int>(m.AdSoyad, m.Id)));
        _musteri.Properties.DataSource = musteriListesi;
    }

    /// <summary>Kayıtlı müşteri seçilince boş ad/telefon alanlarını doldurur.</summary>
    private void MusteridenDoldur()
    {
        if (_musteri.EditValue is not int id || id <= 0) return;
        var m = _musteriler.FirstOrDefault(x => x.Id == id);
        if (m is null) return;
        if (string.IsNullOrWhiteSpace(_ad.Text)) _ad.Text = m.AdSoyad;
        if (string.IsNullOrWhiteSpace(_telefon.Text)) _telefon.Text = m.Telefon ?? "";
    }

    protected override void ModeldenDoldur()
    {
        if (Model.IlanId > 0) _ilan.EditValue = Model.IlanId; // ilan detayından "Randevu ver" ile gelindiyse
        _tarih.DateTime = Model.Tarih.ToDateTime(TimeOnly.MinValue);
        _saat.Time = DateTime.Today.Add(Model.Saat.ToTimeSpan());
        _sure.Value = Model.SureDakika;
        _ad.Text = Model.TalepEdenAd;
        _telefon.Text = Model.TalepEdenTelefon;
        _not.Text = Model.Not ?? "";
    }

    protected override void ModeleAktar()
    {
        Model.IlanId = _ilan.EditValue is int ilan ? ilan : 0;
        Model.MusteriId = _musteri.EditValue is int m && m > 0 ? m : null;
        Model.TalepEdenAd = _ad.Text;
        Model.TalepEdenTelefon = _telefon.Text;
        Model.Tarih = DateOnly.FromDateTime(_tarih.DateTime);
        Model.Saat = TimeOnly.FromDateTime(_saat.Time);
        Model.SureDakika = (int)_sure.Value;
        Model.Not = _not.Text;
    }

    protected override Task KaydetAsync(RandevuEklemeModeli model, ServisKapsami kapsam, CancellationToken ct) =>
        kapsam.Randevular.ElleEkleAsync(model.DtoOlustur(), ct);
}
