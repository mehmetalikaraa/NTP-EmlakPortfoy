namespace Emlak.Api.Endpoints;

/// <summary>Haritadan seçilen noktanın adresi (OpenStreetMap Nominatim; oturum açmış emlakçılar için).</summary>
public static class KonumEndpoints
{
    public static void MapKonum(this RouteGroupBuilder api)
    {
        api.MapGet("/konum/adres", async (double enlem, double boylam, CancellationToken ct) =>
        {
            var adres = await AdresCozumleyici.CozAsync(enlem, boylam, ct);
            return adres is null ? Results.NotFound() : Results.Ok(new { il = adres.Il, ilce = adres.Ilce, mahalle = adres.Mahalle, sokak = adres.Sokak });
        });
    }
}
