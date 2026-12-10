using Emlak.Data.Services;

namespace Emlak.Api.Endpoints;

public static class PanelEndpoints
{
    /// <summary>İstatistik mantığı Emlak.Data.Services.PanelServisi içindedir; uç yalnızca HTTP'ye çevirir.</summary>
    public static void MapPanel(this RouteGroupBuilder api)
    {
        api.MapGet("/panel", async (IPanelServisi panel, CancellationToken ct) => Results.Ok(await panel.GetirAsync(ct)));
    }
}
