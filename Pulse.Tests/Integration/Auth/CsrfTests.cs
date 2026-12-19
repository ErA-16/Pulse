using System.Net;
using System.Net.Http.Json;
using Pulse.Auth;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Auth;

[Collection("Database")]
public sealed class CsrfTests : IAsyncLifetime
{
    private const string Email = "owner@hospital.test";
    private const string Password = "Valid!Password1";
    private readonly DatabaseFixture _database;

    public CsrfTests(DatabaseFixture database)
    {
        _database = database;
    }

    public Task InitializeAsync() => _database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Csrf_ReturnsTokenInHttpOnlyCookie()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/auth/csrf");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CsrfResponse>();
        Assert.NotNull(body);
        Assert.False(string.IsNullOrWhiteSpace(body!.CsrfToken));

        var header = SetCookie(response, "pulse_csrf");
        Assert.Equal(body.CsrfToken, CookieValue(header, "pulse_csrf"));
        Assert.Contains("httponly", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1", header, StringComparison.OrdinalIgnoreCase);
        Assert.False(header.Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CookieMutation_MissingCsrfHeader_ReturnsForbiddenWithoutChangingSession()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();
        _ = await LoginWithCsrfAsync(client);

        using var response = await PostAsync(client, "/api/v1/auth/logout");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "CSRF_FAILED");
        Assert.Equal(1, await DbAssert.CountAsync<AuthSession>(_database));

        using var session = await client.GetAsync("/api/v1/auth/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
    }

    [Fact]
    public async Task CookieMutation_MismatchedCsrfHeader_ReturnsForbidden()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();
        var (csrfToken, _) = await LoginWithCsrfAsync(client);

        using var response = await PostAsync(client, "/api/v1/auth/logout", csrfToken: csrfToken + "x");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "CSRF_FAILED");
        Assert.Equal(1, await DbAssert.CountAsync<AuthSession>(_database));
    }

    [Fact]
    public async Task CookieMutation_MatchingHeaderWithoutCookie_ReturnsForbidden()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();
        var (csrfToken, sessionCookie) = await LoginWithCsrfAsync(client);

        using var headerOnly = factory.CreateClient();
        headerOnly.DefaultRequestHeaders.Add("Cookie", $"pulse_session={sessionCookie}");

        using var response = await PostAsync(headerOnly, "/api/v1/auth/logout", csrfToken: csrfToken);

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "CSRF_FAILED");
        Assert.Equal(1, await DbAssert.CountAsync<AuthSession>(_database));
    }

    [Fact]
    public async Task CookieMutation_OriginMismatch_ReturnsForbidden()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();
        var (csrfToken, _) = await LoginWithCsrfAsync(client);

        using var response = await PostAsync(
            client,
            "/api/v1/auth/logout",
            csrfToken: csrfToken,
            origin: "https://evil.test");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "CSRF_FAILED");
        Assert.Equal(1, await DbAssert.CountAsync<AuthSession>(_database));
    }

    [Fact]
    public async Task CookieMutation_MatchingTokenAndOrigin_Succeeds()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();
        var (csrfToken, _) = await LoginWithCsrfAsync(client);

        using var response = await PostAsync(
            client,
            "/api/v1/auth/logout",
            csrfToken: csrfToken,
            origin: "http://localhost:5173");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await DbAssert.CountAsync<AuthSession>(_database));
    }

    [Fact]
    public async Task AuthorizationHeader_BypassesCsrfCheck()
    {
        await using var factory = new PulseWebAppFactory
        {
            ExtraSettings = new Dictionary<string, string?>
            {
                ["AuthSession:CsrfEnabled"] = "true"
            }
        };
        using var client = factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer fake-token");
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static PulseWebAppFactory CreateCookieFactory()
    {
        var factory = new PulseWebAppFactory
        {
            UseTestAuthentication = false,
            Auth0State = new FakeAuth0State { UserName = Email },
            ExtraSettings = new Dictionary<string, string?>
            {
                ["AuthSession:CsrfEnabled"] = "true"
            }
        };
        var ticks = DateTimeOffset.UtcNow.Ticks;
        factory.TimeProvider.SetUtcNow(new DateTimeOffset(ticks - ticks % 10, TimeSpan.Zero));
        return factory;
    }

    private static async Task<(string CsrfToken, string SessionCookie)> LoginWithCsrfAsync(HttpClient client)
    {
        var csrfToken = await GetCsrfTokenAsync(client);
        using var login = await PostAsync(client, "/api/v1/auth/login", new
        {
            email = Email,
            password = Password
        }, csrfToken);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var sessionCookie = CookieValue(SetCookie(login, "pulse_session"), "pulse_session");
        return (csrfToken, sessionCookie);
    }

    private static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/v1/auth/csrf");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CsrfResponse>();
        Assert.NotNull(body);
        return body!.CsrfToken;
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        object? body = null,
        string? csrfToken = null,
        string? origin = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (csrfToken is not null)
        {
            request.Headers.TryAddWithoutValidation(CsrfMiddleware.HeaderName, csrfToken);
        }

        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation("Origin", origin);
        }

        return await client.SendAsync(request);
    }

    private static string SetCookie(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var values));
        return Assert.Single(values, value =>
            value.StartsWith($"{name}=", StringComparison.Ordinal) && CookieValue(value, name).Length > 0);
    }

    private static string CookieValue(string setCookie, string name)
    {
        var prefix = $"{name}=";
        var start = setCookie.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length;
        var end = setCookie.IndexOf(';', start);
        return end < 0 ? setCookie[start..] : setCookie[start..end];
    }
}
