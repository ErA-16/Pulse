using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Pulse.Common;
using Pulse.Routing;
using Pulse.Tests.Support;

namespace Pulse.Tests.Unit.Routing;

public sealed class RouteServiceTests
{
    private static RouteService CreateService(HttpMessageHandler handler, string apiKey = "test-key")
    {
        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.heigit.org")
        };

        var options = Options.Create(new OpenRouteServiceSettings
        {
            BaseUrl = "https://api.heigit.org",
            ApiKey = apiKey,
            TimeoutSeconds = 5
        });

        return new RouteService(client, options, NullLogger<RouteService>.Instance);
    }

    [Fact]
    public async Task GetDrivingRouteAsync_ReturnsGeometryDistanceAndDuration()
    {
        var handler = new StubHttpMessageHandler(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://api.heigit.org/openrouteservice/v2/directions/driving-car/geojson", request.RequestUri!.ToString());
            Assert.True(request.Headers.TryGetValues("Authorization", out var values));
            Assert.Equal("test-key", Assert.Single(values!));

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {
                      "type": "FeatureCollection",
                      "features": [
                        {
                          "type": "Feature",
                          "properties": {
                            "summary": { "distance": 1250.5, "duration": 180.0 }
                          },
                          "geometry": {
                            "type": "LineString",
                            "coordinates": [
                              [3.3792, 6.5244],
                              [3.3800, 6.5250]
                            ]
                          }
                        }
                      ]
                    }
                    """)
            };
        });

        var route = await CreateService(handler).GetDrivingRouteAsync(6.5244, 3.3792, 6.5250, 3.3800, CancellationToken.None);

        Assert.Equal(2, route.Geometry.Count);
        Assert.Equal(6.5244, route.Geometry[0].Latitude);
        Assert.Equal(3.3792, route.Geometry[0].Longitude);
        Assert.Equal(1250.5, route.DistanceMeters);
        Assert.Equal(180.0, route.DurationSeconds);
        Assert.Contains("openrouteservice", route.Attribution);
    }

    [Fact]
    public async Task GetDrivingRouteAsync_ThrowsServiceUnavailable_WhenKeyIsMissing()
    {
        var service = CreateService(new FailingHttpMessageHandler("OpenRouteService"), apiKey: "");

        var exception = await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            service.GetDrivingRouteAsync(6.5244, 3.3792, 6.5250, 3.3800, CancellationToken.None));

        Assert.Equal("ROUTE_NOT_CONFIGURED", exception.Code);
    }

    [Fact]
    public async Task GetDrivingRouteAsync_ThrowsServiceUnavailable_WhenUpstreamRejectsKey()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var exception = await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            CreateService(handler).GetDrivingRouteAsync(6.5244, 3.3792, 6.5250, 3.3800, CancellationToken.None));

        Assert.Equal("ROUTE_UNAVAILABLE", exception.Code);
    }

    [Fact]
    public async Task GetDrivingRouteAsync_ThrowsServiceUnavailable_WhenJsonIsInvalid()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{not-json")
        });

        var exception = await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            CreateService(handler).GetDrivingRouteAsync(6.5244, 3.3792, 6.5250, 3.3800, CancellationToken.None));

        Assert.Equal("ROUTE_UNAVAILABLE", exception.Code);
    }

    [Fact]
    public async Task GetDrivingRouteAsync_ThrowsServiceUnavailable_WhenRouteHasTooFewPoints()
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                {
                  "features": [
                    {
                      "properties": { "summary": { "distance": 10, "duration": 5 } },
                      "geometry": { "coordinates": [[3.3792, 6.5244]] }
                    }
                  ]
                }
                """)
        });

        var exception = await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            CreateService(handler).GetDrivingRouteAsync(6.5244, 3.3792, 6.5250, 3.3800, CancellationToken.None));

        Assert.Equal("ROUTE_UNAVAILABLE", exception.Code);
    }
}
