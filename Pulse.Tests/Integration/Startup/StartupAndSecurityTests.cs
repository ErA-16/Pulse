using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Startup;

[Collection("Database")]
public sealed class StartupAndSecurityTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;

    public StartupAndSecurityTests(DatabaseFixture database)
    {
        _database = database;
    }

    public Task InitializeAsync() => _database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CorrelationId_UnsafeOrTooLong_IsReplacedWithGeneratedSafeId()
    {
        await using var factory = new PulseWebAppFactory();
        using var client = factory.CreateClient();

        var badId = new string('a', 200) + "\r\n\t<>/";
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.TryAddWithoutValidation("X-Correlation-Id", badId);

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("X-Correlation-Id", out var values));
        var returned = Assert.Single(values);
        Assert.NotEqual(badId, returned);
        Assert.InRange(returned.Length, 1, 64);
        Assert.Matches(new Regex("^[A-Za-z0-9._:-]+$", RegexOptions.CultureInvariant), returned);
    }

    [Fact]
    public async Task Responses_DoNotAllowCaching()
    {
        await using var factory = new PulseWebAppFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Signup_ExceedingRateLimit_ReturnsRateLimitedWithRetryAfter()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?>
            {
                ["RateLimiting:Signup:PermitLimit"] = "1",
                ["RateLimiting:Signup:WindowSeconds"] = "60"
            },
            ConfigureWebHostAction = builder =>
            {
                builder.UseSetting("RateLimiting:Signup:PermitLimit", "1");
                builder.UseSetting("RateLimiting:Signup:WindowSeconds", "60");
            }
        };
        using var client = factory.CreateClient();

        var first = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Rate Limited Hospital",
            email = "rate1@test.com",
            password = "Password1!"
        });
        var second = await client.PostAsJsonAsync("/api/v1/auth/signup", new
        {
            hospitalName = "Rate Limited Hospital 2",
            email = "rate2@test.com",
            password = "Password1!"
        });

        Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);
        var error = await ApiAssert.HasErrorAsync(second, HttpStatusCode.TooManyRequests, "RATE_LIMITED");
        Assert.Equal("RATE_LIMITED", error.Code);
        Assert.True(second.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task Production_NonHttpsKeycloakAuthority_FailsToStart()
    {
        var factory = new PulseWebAppFactory
        {
            EnvironmentName = "Production",
            ExtraSettings = new Dictionary<string, string?>
            {
                ["Keycloak:Authority"] = "http://keycloak.test/realms/pulse",
                ["Keycloak:RequireHttpsMetadata"] = "true"
            }
        };

        try
        {
            Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        }
        finally
        {
            await factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task Production_RequireHttpsMetadataFalse_FailsToStart()
    {
        var factory = new PulseWebAppFactory
        {
            EnvironmentName = "Production",
            ExtraSettings = new Dictionary<string, string?>
            {
                ["Keycloak:Authority"] = "https://keycloak.test/realms/pulse",
                ["Keycloak:RequireHttpsMetadata"] = "false"
            }
        };

        try
        {
            Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        }
        finally
        {
            await factory.DisposeAsync();
        }
    }
}
