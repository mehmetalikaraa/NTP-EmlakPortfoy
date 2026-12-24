using Emlak.Shared;

namespace Emlak.Api.Endpoints;

/// <summary>Müşteri görüşme geçmişi. İş kuralları GorusmeServisi'ndedir; hatalar ortak işleyicide 400/404'e çevrilir.</summary>
public static class GorusmeEndpoints
{
    public static void MapGorusmeler(this RouteGroupBuilder api)
    {
        api.MapGet("/musteriler/{id:int}/gorusmeler", async (int id, IGorusmeServisi s, CancellationToken ct) =>
            Results.Ok((await s.ListeleAsync(id, ct)).Select(g => g.ToDto())));
        api.MapPost("/musteriler/{id:int}/gorusmeler", async (int id, GorusmeKaydetDto d, IGorusmeServisi s, CancellationToken ct) =>
            Results.Created($"/api/musteriler/{id}/gorusmeler", (await s.EkleAsync(id, d, ct)).ToDto())).Dogrula();

        api.MapGet("/gorusmeler/bekleyen", async (IGorusmeServisi s, CancellationToken ct) =>
            Results.Ok((await s.BekleyenAramalarAsync(ct)).Select(g => g.ToDto())));
        api.MapPatch("/gorusmeler/{id:int}/tamamla", async (int id, IGorusmeServisi s, CancellationToken ct) =>
        {
            await s.HatirlatmaTamamlaAsync(id, ct);
            return Results.NoContent();
        });
        api.MapDelete("/gorusmeler/{id:int}", async (int id, IGorusmeServisi s, CancellationToken ct) =>
        {
            await s.SilAsync(id, ct);
            return Results.NoContent();
        });
    }
}
