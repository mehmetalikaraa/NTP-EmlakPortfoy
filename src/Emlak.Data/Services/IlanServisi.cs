using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Shared;

namespace Emlak.Data.Services;

public class IlanServisi : IIlanServisi
{
    private readonly IIlanRepository _ilanlar;
    private readonly IEvSahibiRepository _sahipler;

    public IlanServisi(IIlanRepository ilanlar, IEvSahibiRepository sahipler) { _ilanlar = ilanlar; _sahipler = sahipler; }

    public Task<SayfaliSonuc<Ilan>> ListeleAsync(IlanFiltre filtre, int sayfa = 1, int sayfaBoyutu = 20, CancellationToken ct = default) =>
        _ilanlar.AraAsync(filtre ?? new IlanFiltre(), sayfa, sayfaBoyutu, ct);

    public async Task<Ilan> GetirAsync(int id, CancellationToken ct = default) =>
        await _ilanlar.DetayliGetirAsync(id, false, ct) ?? throw new KayitBulunamadiHatasi("İlan", id);

    public async Task<Ilan> OlusturAsync(IlanKaydetDto dto, CancellationToken ct = default)
    {
        Dogrulayici.Dogrula(dto);
        await EvSahibiKontrolAsync(dto.EvSahibiId, ct);
        var ilan = new Ilan { Durum = dto.Durum ?? IlanDurumu.Aktif };
        Uygula(ilan, dto);
        await _ilanlar.KodlaEkleAsync(ilan, ct);
        return ilan;
    }

    public async Task<Ilan> GuncelleAsync(int id, IlanKaydetDto dto, CancellationToken ct = default)
    {
        Dogrulayici.Dogrula(dto);
        var ilan = await _ilanlar.DetayliGetirAsync(id, true, ct) ?? throw new KayitBulunamadiHatasi("İlan", id);
        await EvSahibiKontrolAsync(dto.EvSahibiId, ct);
        Uygula(ilan, dto);
        if (dto.Durum is { } d) ilan.Durum = d;
        ilan.GuncellemeTarihi = DateTime.UtcNow;
        await _ilanlar.GuncelleAsync(ilan, ct);
        return ilan;
    }

    public async Task<Ilan> DurumDegistirAsync(int id, IlanDurumu durum, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(durum)) throw new DogrulamaHatasi("İlan durumu geçersiz.");
        var ilan = await _ilanlar.DetayliGetirAsync(id, true, ct) ?? throw new KayitBulunamadiHatasi("İlan", id);
        ilan.Durum = durum;
        ilan.GuncellemeTarihi = DateTime.UtcNow;
        await _ilanlar.GuncelleAsync(ilan, ct);
        return ilan;
    }

    public async Task<IReadOnlyList<string>> SilAsync(int id, CancellationToken ct = default)
    {
        var ilan = await _ilanlar.DetayliGetirAsync(id, true, ct) ?? throw new KayitBulunamadiHatasi("İlan", id);
        var dosyalar = ilan.Fotograflar.Select(f => f.DosyaYolu).ToList();
        await _ilanlar.SilAsync(ilan, ct);
        return dosyalar;
    }

    private async Task EvSahibiKontrolAsync(int? evSahibiId, CancellationToken ct)
    {
        if (evSahibiId is { } id && !await _sahipler.VarMiAsync(e => e.Id == id, ct))
            throw new DogrulamaHatasi("Ev sahibi bulunamadı.");
    }

    private static void Uygula(Ilan i, IlanKaydetDto d)
    {
        i.Baslik = d.Baslik.Trim(); i.Aciklama = d.Aciklama; i.Tur = d.Tur; i.Tip = d.Tip; i.Fiyat = d.Fiyat;
        i.Il = d.Il.Trim(); i.Ilce = d.Ilce.Trim(); i.Mahalle = d.Mahalle?.Trim();
        i.OdaSayisi = d.OdaSayisi; i.Oda = IlanKodUretici.OdaToplam(d.OdaSayisi);
        i.M2 = d.M2; i.BinaYasi = d.BinaYasi; i.Kat = d.Kat; i.EvSahibiId = d.EvSahibiId;
        // Konum ya tam (enlem+boylam) ya da hiç saklanır.
        (i.Enlem, i.Boylam) = d.Enlem is { } en && d.Boylam is { } boy ? (en, boy) : ((double?)null, (double?)null);
    }
}
