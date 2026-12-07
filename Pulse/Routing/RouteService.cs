using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Pulse.Common;

namespace Pulse.Routing;

public sealed class RouteService(
    HttpClient httpClient,
    IOptions<OpenRouteServiceSettings> options,
    ILogger<RouteService> logger)
{
    private const string Attribution = "Routing by openrouteservice.org | Data (c) OpenStreetMap contributors";

    public async Task<RouteResponse> GetDrivingRouteAsync(
        double fromLatitude,
        double fromLongitude,
        double toLatitude,
        double toLongitude,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            throw new ServiceUnavailableException("ROUTE_NOT_CONFIGURED", "Road directions are unavailable right now. Showing a direct line instead.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "openrouteservice/v2/directions/driving-car/geojson");
        request.Headers.TryAddWithoutValidation("Authorization", settings.ApiKey);
        request.Content = JsonContent.Create(new
        {
            coordinates = new[]
            {
                new[] { fromLongitude, fromLatitude },
                new[] { toLongitude, toLatitude }
            }
        });

        HttpResponseMessage response;

        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("OpenRouteService route request timed out after {TimeoutSeconds} seconds", settings.TimeoutSeconds);
            throw new ServiceUnavailableException("ROUTE_UNAVAILABLE", "Road routing is unavailable. Showing a direct line instead.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "OpenRouteService route request failed");
            throw new ServiceUnavailableException("ROUTE_UNAVAILABLE", "Road routing is unavailable. Showing a direct line instead.");
        }

        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                logger.LogError("OpenRouteService rejected the configured API key with status {StatusCode}", (int)response.StatusCode);
                throw new ServiceUnavailableException("ROUTE_UNAVAILABLE", "Road routing is unavailable. Showing a direct line instead.");
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("OpenRouteService returned status {StatusCode}", (int)response.StatusCode);
                throw new ServiceUnavailableException("ROUTE_UNAVAILABLE", "Road routing is unavailable. Showing a direct line instead.");
            }

            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

                return ParseResponse(document.RootElement);
            }
            catch (JsonException exception)
            {
                logger.LogWarning(exception, "OpenRouteService returned invalid JSON");
                throw new ServiceUnavailableException("ROUTE_UNAVAILABLE", "Road routing is unavailable. Showing a direct line instead.");
            }
            catch (InvalidOperationException exception)
            {
                logger.LogWarning(exception, "OpenRouteService response did not contain a usable route");
                throw new ServiceUnavailableException("ROUTE_UNAVAILABLE", "Road routing is unavailable. Showing a direct line instead.");
            }
            catch (KeyNotFoundException exception)
            {
                logger.LogWarning(exception, "OpenRouteService response did not contain the expected route fields");
                throw new ServiceUnavailableException("ROUTE_UNAVAILABLE", "Road routing is unavailable. Showing a direct line instead.");
            }
        }
    }

    private static RouteResponse ParseResponse(JsonElement root)
    {
        var feature = root.GetProperty("features")[0];
        var geometry = feature.GetProperty("geometry");
        var coordinates = geometry.GetProperty("coordinates");

        var points = new List<RouteCoordinate>();

        foreach (var coordinate in coordinates.EnumerateArray())
        {
            var values = coordinate.EnumerateArray().ToArray();

            if (values.Length < 2)
            {
                throw new InvalidOperationException("OpenRouteService coordinate did not contain longitude and latitude.");
            }

            var longitude = values[0].GetDouble();
            var latitude = values[1].GetDouble();

            if (longitude < -180 || longitude > 180 || latitude < -90 || latitude > 90)
            {
                throw new InvalidOperationException("OpenRouteService returned an out-of-range coordinate.");
            }

            points.Add(new RouteCoordinate(latitude, longitude));
        }

        if (points.Count < 2)
        {
            throw new InvalidOperationException("OpenRouteService returned fewer than two route points.");
        }

        var summary = feature.GetProperty("properties").GetProperty("summary");
        var distance = summary.GetProperty("distance").GetDouble();
        var duration = summary.GetProperty("duration").GetDouble();

        if (distance < 0 || duration < 0)
        {
            throw new InvalidOperationException("OpenRouteService returned a negative distance or duration.");
        }

        return new RouteResponse(points, distance, duration, Attribution);
    }
}
