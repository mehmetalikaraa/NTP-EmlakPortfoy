using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using Emlak.Data;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Modeller;

namespace Emlak.WinForms.Formlar;

/// <summary>Ev sahibi ekleme/düzenleme penceresi.</summary>
public sealed class EvSahibiDuzenleFormu : KayitDuzenleFormu<EvSahibiDuzenlemeModeli>
{
    private readonly TextEdit _ad = new();
    private readonly TextEdit _telefon = new();
    private readonly TextEdit _email = new();
    private readonly MemoEdit _not = new();

    public EvSahibiDuzenleFormu(UygulamaBaglami baglam, EvSahibiDuzenlemeModeli model)
        : base(baglam, model, model.YeniKayit ? "Yeni ev sahibi" : "Ev sahibini düzenle")
    {
        this.BoyutAyarla(560, 340);
    }

    protected override void AlanlariOlustur()
    {
        Ekle("Ad soyad *", _ad);
        Ekle("Telefon", _telefon);
        Ekle("E-posta", _email);
        var not = Ekle("Not", _not);
        not.SizeConstraintsType = SizeConstraintsType.Custom;
        not.MinSize = LogicalToDeviceUnits(new Size(100, 80));
        not.MaxSize = LogicalToDeviceUnits(new Size(0, 140));

        Dogrulama.SetValidationRule(_ad, Kurallar.Gerekli("Ad soyad gerekli."));
        Dogrulama.SetValidationRule(_email, Kurallar.Desen("E-posta geçersiz.", @"^[^@\s]+@[^@\s]+\.[^@\s]+$"));
    }

    protected override void ModeldenDoldur()
    {
        _ad.Text = Model.AdSoyad;
        _telefon.Text = Model.Telefon ?? "";
        _email.Text = Model.Email ?? "";
        _not.Text = Model.Not ?? "";
    }

    protected override void ModeleAktar()
    {
        Model.AdSoyad = _ad.Text;
        Model.Telefon = _telefon.Text;
        Model.Email = _email.Text;
        Model.Not = _not.Text;
    }

    protected override async Task KaydetAsync(EvSahibiDuzenlemeModeli model, ServisKapsami kapsam, CancellationToken ct)
    {
        var dto = model.DtoOlustur();
        if (model.Id is { } id) await kapsam.EvSahipleri.GuncelleAsync(id, dto, ct);
        else await kapsam.EvSahipleri.OlusturAsync(dto, ct);
    }
}
