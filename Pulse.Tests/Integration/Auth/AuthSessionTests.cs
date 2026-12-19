using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Pulse.Auth;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Auth;

[Collection("Database")]
public sealed class AuthSessionTests : IAsyncLifetime
{
    private const string Email = "owner@hospital.test";
    private const string Password = "Valid!Password1";
    private readonly DatabaseFixture _database;

    public AuthSessionTests(DatabaseFixture database)
    {
        _database = database;
    }

    public Task InitializeAsync() => _database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Login_IssuesOpaqueHttpOnlyCookieAndStoresHashedSession()
    {
        var state = new FakeAuth0State
        {
            Subject = "auth0|session-test",
            PulseUserId = Guid.NewGuid().ToString(),
            HospitalId = Guid.NewGuid().ToString(),
            UserName = Email
        };
        await using var factory = CreateCookieFactory(state);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = Email,
            password = Password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(session);
        Assert.True(session!.Authenticated);
        Assert.Contains("hospital", session.Roles);
        Assert.Equal(state.HospitalId, session.HospitalId);
        Assert.Equal(Email, session.UserName);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("accessToken", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("refreshToken", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("idToken", body, StringComparison.OrdinalIgnoreCase);

        var header = SetCookie(response, "pulse_session");
        var cookieValue = CookieValue(header, "pulse_session");
        Assert.NotEmpty(cookieValue);
        Assert.DoesNotContain(".", cookieValue);
        Assert.Contains("httponly", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", header, StringComparison.OrdinalIgnoreCase);
        Assert.False(header.Contains("secure", StringComparison.OrdinalIgnoreCase));

        await using (var db = DbAssert.CreateContext(_database))
        {
            var stored = Assert.Single(await db.AuthSessions.AsNoTracking().ToListAsync());
            Assert.Equal(64, stored.Id.Length);
            Assert.True(stored.Id.All(Uri.IsHexDigit));
            Assert.NotEqual(cookieValue, stored.Id);
            Assert.Equal(state.PulseUserId, stored.Subject);
            Assert.NotEmpty(stored.Ticket);
            Assert.Equal(factory.TimeProvider.GetUtcNow(), stored.CreatedAt);
            Assert.Equal(factory.TimeProvider.GetUtcNow().AddDays(7), stored.ExpiresAt);
        }

        using var sessionResponse = await client.GetAsync("/api/v1/auth/session");
        Assert.Equal(HttpStatusCode.OK, sessionResponse.StatusCode);
        var current = await sessionResponse.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(current);
        Assert.True(current!.Authenticated);
        Assert.Equal(state.Roles, current.Roles);
        Assert.Equal(state.HospitalId, current.HospitalId);
        Assert.Equal(Email, current.UserName);
    }

    [Fact]
    public async Task Session_WithoutValidCookie_ReturnsUnauthorized()
    {
        await using var factory = CreateCookieFactory();
        using var anonymous = factory.CreateClient();

        using var missing = await anonymous.GetAsync("/api/v1/auth/session");
        await ApiAssert.HasErrorAsync(missing, HttpStatusCode.Unauthorized, "UNAUTHORIZED");

        using var invalid = factory.CreateClient();
        invalid.DefaultRequestHeaders.Add("Cookie", "pulse_session=not-a-real-session");

        using var response = await invalid.GetAsync("/api/v1/auth/session");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        Assert.Equal(0, await DbAssert.CountAsync<AuthSession>(_database));
    }

    [Fact]
    public async Task Login_Again_RotatesSessionAndRevokesPreviousCookie()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();

        using var first = await LoginAsync(client);
        var firstCookie = CookieValue(SetCookie(first, "pulse_session"), "pulse_session");
        Assert.Equal(1, await DbAssert.CountAsync<AuthSession>(_database));

        using var second = await LoginAsync(client);
        var secondCookie = CookieValue(SetCookie(second, "pulse_session"), "pulse_session");

        Assert.NotEqual(firstCookie, secondCookie);
        Assert.Equal(1, await DbAssert.CountAsync<AuthSession>(_database));

        using var oldClient = factory.CreateClient();
        oldClient.DefaultRequestHeaders.Add("Cookie", $"pulse_session={firstCookie}");
        using var oldSession = await oldClient.GetAsync("/api/v1/auth/session");
        await ApiAssert.HasErrorAsync(oldSession, HttpStatusCode.Unauthorized, "UNAUTHORIZED");

        using var currentSession = await client.GetAsync("/api/v1/auth/session");
        Assert.Equal(HttpStatusCode.OK, currentSession.StatusCode);
    }

    [Fact]
    public async Task Login_WithWrongPassword_KeepsExistingSessionValid()
    {
        var state = new FakeAuth0State { UserName = Email };
        await using var factory = CreateCookieFactory(state);
        using var client = factory.CreateClient();
        using (await LoginAsync(client))
        {
        }

        state.Handler = (_, _) => Task.FromResult(
            FakeAuth0Handler.Json(HttpStatusCode.Unauthorized, new { error = "invalid_grant" }));

        using var failed = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = Email,
            password = "Wrong!Password1"
        });

        await ApiAssert.HasErrorAsync(failed, HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
        Assert.Equal(1, await DbAssert.CountAsync<AuthSession>(_database));

        using var sessionResponse = await client.GetAsync("/api/v1/auth/session");
        Assert.Equal(HttpStatusCode.OK, sessionResponse.StatusCode);
        var current = await sessionResponse.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(current);
        Assert.True(current!.Authenticated);
    }

    [Fact]
    public async Task Logout_RemovesSessionAndClearsCookie()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();
        using (await LoginAsync(client))
        {
        }

        Assert.Equal(1, await DbAssert.CountAsync<AuthSession>(_database));

        using var response = await client.PostAsync("/api/v1/auth/logout", content: null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await DbAssert.CountAsync<AuthSession>(_database));
        var cleared = ClearedSetCookie(response, "pulse_session");
        Assert.Equal(string.Empty, CookieValue(cleared, "pulse_session"));
        Assert.Contains("expires=", cleared, StringComparison.OrdinalIgnoreCase);

        using var afterLogout = await client.GetAsync("/api/v1/auth/session");
        await ApiAssert.HasErrorAsync(afterLogout, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Session_SlidingRenewal_ExtendsIdleTimeout()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();
        using (await LoginAsync(client))
        {
        }

        var signedInAt = factory.TimeProvider.GetUtcNow();
        factory.TimeProvider.Advance(TimeSpan.FromMinutes(20));

        using var first = await client.GetAsync("/api/v1/auth/session");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        await using (var db = DbAssert.CreateContext(_database))
        {
            var stored = await db.AuthSessions.AsNoTracking().SingleAsync();
            Assert.Equal(signedInAt.AddMinutes(20), stored.LastSeenAt);
            Assert.Equal(signedInAt.AddDays(7), stored.ExpiresAt);
        }

        factory.TimeProvider.Advance(TimeSpan.FromMinutes(20));

        using var second = await client.GetAsync("/api/v1/auth/session");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        await using (var db = DbAssert.CreateContext(_database))
        {
            var stored = await db.AuthSessions.AsNoTracking().SingleAsync();
            Assert.Equal(signedInAt.AddMinutes(40), stored.LastSeenAt);
            Assert.Equal(signedInAt.AddDays(7), stored.ExpiresAt);
        }
    }

    [Fact]
    public async Task Session_IdleTimeout_ReturnsUnauthorized()
    {
        await using var factory = CreateCookieFactory();
        using var client = factory.CreateClient();
        using (await LoginAsync(client))
        {
        }

        factory.TimeProvider.Advance(TimeSpan.FromMinutes(30) + TimeSpan.FromSeconds(1));

        using var response = await client.GetAsync("/api/v1/auth/session");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task Session_AbsoluteTimeout_ReturnsUnauthorizedAfterRenewals()
    {
        await using var factory = CreateCookieFactory(settings: new Dictionary<string, string?>
        {
            ["AuthSession:IdleTimeoutMinutes"] = "1440",
            ["AuthSession:AbsoluteTimeoutDays"] = "2"
        });
        using var client = factory.CreateClient();
        using (await LoginAsync(client))
        {
        }

        factory.TimeProvider.Advance(TimeSpan.FromHours(20));
        using (var active = await client.GetAsync("/api/v1/auth/session"))
        {
            Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        }

        factory.TimeProvider.Advance(TimeSpan.FromHours(20));
        using (var active = await client.GetAsync("/api/v1/auth/session"))
        {
            Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        }

        factory.TimeProvider.Advance(TimeSpan.FromHours(8) + TimeSpan.FromSeconds(1));

        using var expired = await client.GetAsync("/api/v1/auth/session");
        await ApiAssert.HasErrorAsync(expired, HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    private static PulseWebAppFactory CreateCookieFactory(
        FakeAuth0State? state = null,
        Dictionary<string, string?>? settings = null)
    {
        var factory = new PulseWebAppFactory
        {
            UseTestAuthentication = false,
            Auth0State = state ?? new FakeAuth0State { UserName = Email },
            ExtraSettings = settings ?? new Dictionary<string, string?>()
        };
        SetTimeToNow(factory.TimeProvider);
        return factory;
    }

    private static void SetTimeToNow(FakeTimeProvider timeProvider)
    {
        var ticks = DateTimeOffset.UtcNow.Ticks;
        timeProvider.SetUtcNow(new DateTimeOffset(ticks - ticks % 10, TimeSpan.Zero));
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = Email,
            password = Password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response;
    }

    private static string SetCookie(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var values));
        return Assert.Single(values, value =>
            value.StartsWith($"{name}=", StringComparison.Ordinal) && CookieValue(value, name).Length > 0);
    }

    private static string ClearedSetCookie(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var values));
        return Assert.Single(values, value =>
            value.StartsWith($"{name}=", StringComparison.Ordinal) && CookieValue(value, name).Length == 0);
    }

    private static string CookieValue(string setCookie, string name)
    {
        var prefix = $"{name}=";
        var start = setCookie.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length;
        var end = setCookie.IndexOf(';', start);
        return end < 0 ? setCookie[start..] : setCookie[start..end];
    }
}
