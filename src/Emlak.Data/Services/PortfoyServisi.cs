using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Shared;

namespace Emlak.Data.Services;

/// <summary>Müşteri-ilan eşleşmesi ve portföy PDF'i üretimi.</summary>
public class PortfoyServisi : IPortfoyServisi
{
    private readonly IMusteriRepository _musteriler;
    private readonly IIlanRepository _ilanlar;
    private readonly IPortfoyRepository _portfoyler;
    private readonly EslestirmeServisi _eslestirme;
    private readonly PortfoyPdfServisi _pdf;
    private readonly TimeProvider _zaman;

    public PortfoyServisi(IMusteriRepository musteriler, IIlanRepository ilanlar, IPortfoyRepository portfoyler,
        EslestirmeServisi eslestirme, PortfoyPdfServisi pdf, TimeProvider zaman)
    { _musteriler = musteriler; _ilanlar = ilanlar; _portfoyler = portfoyler; _eslestirme = eslestirme; _pdf = pdf; _zaman = zaman; }

    public async Task<List<EslesenIlan>> EslesenIlanlarAsync(int musteriId, int? minUyum = null, CancellationToken ct = default)
    {
        var m = await _musteriler.GetirAsync(musteriId, ct) ?? throw new KayitBulunamadiHatasi("Müşteri", musteriId);
        var esik = minUyum ?? EslestirmeServisi.VarsayilanEsik;
        var adaylar = await _ilanlar.AktifIlanlarAsync(m.ArananTur, ct);
        return adaylar.Select(i => new EslesenIlan(i, _eslestirme.Puanla(m, i)))
            .Where(x => x.Uyum >= esik && x.Uyum > 0).OrderByDescending(x => x.Uyum).ThenBy(x => x.Ilan.Fiyat).ToList();
    }

    public async Task<List<EslesenMusteri>> EslesenMusterilerAsync(int ilanId, int? minUyum = null, CancellationToken ct = default)
    {
        var ilan = await _ilanlar.GetirAsync(ilanId, ct) ?? throw new KayitBulunamadiHatasi("İlan", ilanId);
        var esik = minUyum ?? EslestirmeServisi.VarsayilanEsik;
        return (await _musteriler.ListeleAsync(null, ct))
            .Select(m => new EslesenMusteri(m, _eslestirme.Puanla(m, ilan)))
            .Where(x => x.Uyum >= esik && x.Uyum > 0).OrderByDescending(x => x.Uyum).ThenBy(x => x.Musteri.AdSoyad).ToList();
    }

    public async Task<PortfoyUretimSonucu> PdfOlusturAsync(PortfoyOlusturDto dto, string emlakciAdi, string genelUrl, CancellationToken ct = default)
    {
        Dogrulayici.Dogrula(dto);
        var musteri = await _musteriler.GetirAsync(dto.MusteriId, ct) ?? throw new KayitBulunamadiHatasi("Müşteri", dto.MusteriId);
        var idler = dto.IlanIdleri.Distinct().ToList();
        var ilanlar = await _ilanlar.DetayliListeleAsync(idler, ct);
        if (ilanlar.Count != idler.Count) throw new DogrulamaHatasi("Seçilen ilanlardan bazıları bulunamadı.");
        var sirali = idler.Select(id => ilanlar.First(i => i.Id == id)).ToList();

        var simdi = _zaman.GetUtcNow().UtcDateTime;
        var bytes = _pdf.Uret(musteri, string.IsNullOrWhiteSpace(emlakciAdi) ? "Emlak Danışmanı" : emlakciAdi, sirali, genelUrl, simdi);
        var ad = $"portfoy-m{musteri.Id}-{Zaman.YerelDen(simdi):yyyyMMdd-HHmmss}.pdf";
        var kayit = new Portfoy { MusteriId = musteri.Id, OlusturmaTarihi = simdi, PdfAdi = ad };
        kayit.Ilanlar.AddRange(idler.Select(id => new PortfoyIlani { IlanId = id }));
        await _portfoyler.EkleAsync(kayit, ct);
        return new PortfoyUretimSonucu(kayit, bytes);
    }

    public Task<List<Portfoy>> GecmisAsync(CancellationToken ct = default) => _portfoyler.GecmisAsync(ct);
}
