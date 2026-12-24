using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Core.Modeller;

/// <summary>Kazanç sayfasındaki ve rapordaki satış satırı.</summary>
public sealed class SatisSatiri : SatirModeli<Satis>
{
    public SatisSatiri(Satis s) : base(s.Id, s)
    {
        Tarih = s.Tarih.ToDateTime(TimeOnly.MinValue);
        IlanBaslik = s.IlanBaslik;
        Tur = s.Tur == IlanTuru.Satilik ? "Satış" : "Kiralama";
        AliciAd = s.AliciAd;
        SonFiyat = s.SonFiyat;
        Komisyon = s.Komisyon;
    }

    public DateTime Tarih { get; }
    public string IlanBaslik { get; }
    public string Tur { get; }
    public string AliciAd { get; }
    public decimal SonFiyat { get; }
    public decimal Komisyon { get; }

    /// <summary>Satıra çift tıklanınca gösterilen ayrıntı.</summary>
    public string Ayrinti
    {
        get
        {
            var fark = Kaynak.SonFiyat - Kaynak.ListeFiyati;
            var l = new List<string>
            {
                IlanBaslik,
                $"{Tur}: {Tarih.ToString("dd.MM.yyyy", Bicimlendirici.Tr)}",
                $"{(Kaynak.Tur == IlanTuru.Satilik ? "Alıcı" : "Kiracı")}: {AliciAd}" + (Kaynak.AliciTelefon is { } t ? $" ({t})" : ""),
                $"İlan fiyatı: {Bicimlendirici.Para(Kaynak.ListeFiyati)}",
                $"Son fiyat: {Bicimlendirici.Para(SonFiyat)}" + (fark == 0 ? "" : $" ({(fark > 0 ? "+" : "-")}{Bicimlendirici.Para(Math.Abs(fark))})"),
                $"Komisyon: {Bicimlendirici.Para(Komisyon)}"
            };
            if (Kaynak.Not is { } n) l.Add($"Not: {n}");
            return string.Join(Environment.NewLine, l);
        }
    }
}

/// <summary>Satış / kiralama kapatma penceresinin modeli. Son fiyat değiştikçe komisyon önerisi yenilenir (elle değiştirilmediyse).</summary>
public sealed class SatisKapatmaModeli : DuzenlemeModeli<SatisKapatDto>
{
    private decimal _sonFiyat;

    public SatisKapatmaModeli(Ilan ilan)
    {
        ArgumentNullException.ThrowIfNull(ilan);
        IlanId = ilan.Id;
        IlanBaslik = ilan.Baslik;
        Tur = ilan.Tur;
        SonFiyat = ilan.Fiyat;
    }

    public int IlanId { get; }
    public string IlanBaslik { get; }
    public IlanTuru Tur { get; }
    public int? MusteriId { get; set; }
    public string AliciAd { get; set; } = "";
    public string? AliciTelefon { get; set; }
    public decimal Komisyon { get; private set; }
    public bool KomisyonElleGirildi { get; private set; }
    public DateOnly Tarih { get; set; } = Zaman.YerelTarih(DateTime.UtcNow);
    public string? Not { get; set; }

    public decimal SonFiyat
    {
        get => _sonFiyat;
        set
        {
            _sonFiyat = value;
            if (!KomisyonElleGirildi) Komisyon = KomisyonHesabi.Oner(Tur, value);
        }
    }

    public void KomisyonGir(decimal tutar)
    {
        if (tutar == Komisyon) return;
        Komisyon = tutar;
        KomisyonElleGirildi = true;
    }

    public override IReadOnlyList<string> Dogrula()
    {
        var h = new List<string>();
        if (string.IsNullOrWhiteSpace(AliciAd)) h.Add(Tur == IlanTuru.Satilik ? "Alıcı adı gerekli." : "Kiracı adı gerekli.");
        if (SonFiyat <= 0) h.Add("Son fiyat 0'dan büyük olmalı.");
        if (Komisyon < 0) h.Add("Komisyon negatif olamaz.");
        if (Tarih > Zaman.YerelTarih(DateTime.UtcNow)) h.Add("Kapanış tarihi gelecekte olamaz.");
        return h;
    }

    public override SatisKapatDto DtoOlustur() => new()
    {
        IlanId = IlanId, MusteriId = MusteriId, AliciAd = AliciAd.Trim(), AliciTelefon = Kirp(AliciTelefon),
        SonFiyat = SonFiyat, Komisyon = Komisyon, Tarih = Tarih, Not = Kirp(Not)
    };
}
