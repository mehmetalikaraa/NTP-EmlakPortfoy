using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Shared;

namespace Emlak.Data.Services;

public class MusteriServisi : IMusteriServisi
{
    private readonly IMusteriRepository _repo;
    public MusteriServisi(IMusteriRepository repo) { _repo = repo; }

    public Task<List<Musteri>> ListeleAsync(string? arama = null, CancellationToken ct = default) => _repo.AraAsync(arama, ct);

    public async Task<Musteri> GetirAsync(int id, CancellationToken ct = default) =>
        await _repo.GetirAsync(id, ct) ?? throw new KayitBulunamadiHatasi("Müşteri", id);

    public async Task<Musteri> OlusturAsync(MusteriDto dto, CancellationToken ct = default)
    {
        Dogrula(dto);
        var m = new Musteri();
        m.Uygula(dto);
        await _repo.EkleAsync(m, ct);
        return m;
    }

    public async Task<Musteri> GuncelleAsync(int id, MusteriDto dto, CancellationToken ct = default)
    {
        Dogrula(dto);
        var m = await GetirAsync(id, ct);
        m.Uygula(dto);
        await _repo.GuncelleAsync(m, ct);
        return m;
    }

    public async Task SilAsync(int id, CancellationToken ct = default) => await _repo.SilAsync(await GetirAsync(id, ct), ct);

    private static void Dogrula(MusteriDto dto)
    {
        Dogrulayici.Dogrula(dto);
        if (dto.MinFiyat is { } mn && dto.MaxFiyat is { } mx && mn > mx)
            throw new DogrulamaHatasi("En düşük fiyat, en yüksek fiyattan büyük olamaz.");
        if (dto.MinOda is { } o1 && dto.MaxOda is { } o2 && o1 > o2)
            throw new DogrulamaHatasi("En az oda sayısı, en çok oda sayısından büyük olamaz.");
        if (dto.MinM2 is { } a1 && dto.MaxM2 is { } a2 && a1 > a2)
            throw new DogrulamaHatasi("En düşük m², en yüksek m²'den büyük olamaz.");
    }
}

public class EvSahibiServisi : IEvSahibiServisi
{
    private readonly IEvSahibiRepository _repo;
    public EvSahibiServisi(IEvSahibiRepository repo) { _repo = repo; }

    public Task<List<EvSahibi>> ListeleAsync(CancellationToken ct = default) => _repo.ListeleAsync(null, ct);

    public async Task<EvSahibi> GetirAsync(int id, CancellationToken ct = default) =>
        await _repo.GetirAsync(id, ct) ?? throw new KayitBulunamadiHatasi("Ev sahibi", id);

    public async Task<EvSahibi> OlusturAsync(EvSahibiDto dto, CancellationToken ct = default)
    {
        Dogrulayici.Dogrula(dto);
        var x = new EvSahibi();
        Uygula(x, dto);
        await _repo.EkleAsync(x, ct);
        return x;
    }

    public async Task<EvSahibi> GuncelleAsync(int id, EvSahibiDto dto, CancellationToken ct = default)
    {
        Dogrulayici.Dogrula(dto);
        var x = await GetirAsync(id, ct);
        Uygula(x, dto);
        await _repo.GuncelleAsync(x, ct);
        return x;
    }

    public async Task SilAsync(int id, CancellationToken ct = default) => await _repo.SilAsync(await GetirAsync(id, ct), ct);

    private static void Uygula(EvSahibi x, EvSahibiDto d) { x.AdSoyad = d.AdSoyad.Trim(); x.Telefon = d.Telefon; x.Email = d.Email; x.Not = d.Not; }
}
