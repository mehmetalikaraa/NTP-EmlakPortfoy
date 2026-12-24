using Emlak.Shared;

namespace Emlak.Api.Endpoints;

/// <summary>Satış/kiralama kapatma ve kazanç. Kurallar SatisServisi'ndedir; hatalar ortak işleyicide HTTP koduna çevrilir.</summary>
public static class SatisEndpoints
{
    public static void MapSatislar(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/satislar");
        g.MapGet("", async (ISatisServisi s, DateOnly? baslangic, DateOnly? bitis, CancellationToken ct) =>
            Results.Ok((await s.ListeleAsync(baslangic, bitis, ct)).Select(x => x.ToDto())));
        g.MapPost("", async (SatisKapatDto d, ISatisServisi s, CancellationToken ct) =>
        {
            var satis = await s.KapatAsync(d, ct);
            return Results.Created($"/api/satislar/{satis.Id}", satis.ToDto());
        }).Dogrula();
        g.MapDelete("/{id:int}", async (int id, ISatisServisi s, CancellationToken ct) =>
        {
            await s.GeriAlAsync(id, ct);
            return Results.NoContent();
        });
        api.MapGet("/kazanc", async (ISatisServisi s, int? ay, CancellationToken ct) => Results.Ok(await s.KazancAsync(ay ?? 12, ct)));
    }
}
