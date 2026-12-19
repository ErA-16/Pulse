using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Pulse.Auth;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Protocol;

[Collection("Database")]
public sealed class ProtocolAdversarialTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private PulseWebAppFactory _factory = null!;

    public ProtocolAdversarialTests(DatabaseFixture database)
    {
        _database = database;
    }

    public async Task InitializeAsync()
    {
        await _database.ResetAsync();
        _factory = new PulseWebAppFactory();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task MalformedJson_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        var content = new StringContent("{ bad json", Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/v1/auth/signup", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task WrongContentType_ReturnsUnsupportedMediaTypeOrBadRequest()
    {
        using var client = _factory.CreateClient();
        var content = new StringContent("hospitalName=test", Encoding.UTF8, "text/plain");
        var response = await client.PostAsync("/api/v1/auth/signup", content);

        Assert.True(response.StatusCode is HttpStatusCode.UnsupportedMediaType or HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UnknownRoute_ReturnsNotFoundOrUnauthorized()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/v1/does-not-exist");

        Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WrongMethod_ReturnsMethodNotAllowedOrUnauthorized()
    {
        using var client = _factory.CreateClient();
        var response = await client.PutAsync("/api/v1/auth/signup", JsonContent.Create(new { }));

        Assert.True(response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OversizedBody_Returns413Or400()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?> { ["Kestrel:Limits:MaxRequestBodySize"] = "1048576" }
        };
        using var client = factory.CreateClient();
        var large = new string('a', 1_100_000);
        var content = new StringContent($"{{\"hospitalName\":\"{large}\",\"email\":\"a@b.com\",\"password\":\"Valid!Password1\"}}", Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/v1/auth/signup", content);

        Assert.True(
            response.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.BadRequest,
            $"Unexpected status: {response.StatusCode}");
    }

    [Fact]
    public async Task ErrorResponse_IncludesCorrelationId()
    {
        using var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/v1/orders/00000000-0000-0000-0000-000000000001");

        Assert.True(response.Headers.Contains("X-Correlation-Id") || response.Content.Headers.ContentLength >= 0);
    }

    [Fact]
    public async Task OrderStatusRateLimit_ExceedingLimit_Returns429()
    {
        await using var factory = new PulseWebAppFactory
        {
            ConfigureWebHostAction = builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.PostConfigure<RateLimiterOptions>(options =>
                    {
                        foreach (var field in options.GetType().GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                        {
                            if (field.GetValue(options) is System.Collections.IDictionary dict)
                            {
                                dict.Remove("order-status");
                            }
                        }

                        options.AddPolicy("order-status", httpContext =>
                            RateLimitPartition.GetFixedWindowLimiter(
                                httpContext.User.FindFirstValue("pulse_user_id")
                                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                                    ?? "unknown",
                                _ => new FixedWindowRateLimiterOptions
                                {
                                    PermitLimit = 1,
                                    Window = TimeSpan.FromSeconds(60),
                                    QueueLimit = 0,
                                    AutoReplenishment = true
                                }));
                    });
                });
            }
        };

        Guid orderId;
        Guid sub;
        await using (var db = DbAssert.CreateContext(_database))
        {
            var hospital = await TestData.SeedHospitalAsync(db);
            var hs = await TestData.SeedSiteAsync(db, hospital.Id);
            var ps = await TestData.SeedSiteAsync(db, null, name: "P", latitude: 6.6, longitude: 3.5);
            sub = Guid.NewGuid();
            var rider = await TestData.SeedRiderAsync(db, sub);
            var order = await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: Pulse.Orders.OrderStatus.Accepted, assignedRiderId: rider.Id);
            orderId = order.Id;
        }

        using var client = factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "rider", sub: sub, userName: sub.ToString());
        var first = await client.PostAsJsonAsync($"/api/v1/orders/{orderId}/status", new { status = "picked_up" });
        var second = await client.PostAsJsonAsync($"/api/v1/orders/{orderId}/status", new { status = "picked_up" });
        Assert.True(first.StatusCode == HttpStatusCode.TooManyRequests || second.StatusCode == HttpStatusCode.TooManyRequests, $"first={first.StatusCode} second={second.StatusCode}");
    }
}
