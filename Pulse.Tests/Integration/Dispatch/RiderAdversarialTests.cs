using System.Net;
using System.Net.Http.Json;
using Pulse.Auth;
using Pulse.Data;
using Pulse.Dispatch;
using Pulse.Orders;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Dispatch;

[Collection("Database")]
public sealed class RiderAdversarialTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private PulseWebAppFactory _factory = null!;

    public RiderAdversarialTests(DatabaseFixture database) => _database = database;
    public async Task InitializeAsync() { await _database.ResetAsync(); _factory = new PulseWebAppFactory(); }
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static void AuthRider(HttpClient client, Guid sub, string user = "rider-user")
    {
        client.DefaultRequestHeaders.Add("X-Test-Authenticated", "true");
        client.DefaultRequestHeaders.Add("X-Test-Sub", sub.ToString());
        client.DefaultRequestHeaders.Add("X-Test-User", user);
        client.DefaultRequestHeaders.Add("X-Test-Roles", "rider");
    }

    [Fact]
    public async Task GetMe_RiderNotRegistered_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());
        var response = await client.GetAsync("/api/v1/riders/me");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Availability_RiderNotRegistered_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());
        var response = await client.PutAsJsonAsync("/api/v1/riders/me/availability", new { isAvailable = true });
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Availability_MissingField_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.PutAsJsonAsync("/api/v1/riders/me/availability", new { });
        await ApiAssert.HasValidationErrorAsync(response, "IsAvailable");
    }

    [Fact]
    public async Task Availability_UnapprovedRider_ReturnsForbidden()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub, approvalStatus: Pulse.Admin.RiderApprovalStatus.Pending);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.PutAsJsonAsync("/api/v1/riders/me/availability", new { isAvailable = true });
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Location_RiderNotRegistered_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());
        var response = await client.PutAsJsonAsync("/api/v1/riders/me/location", new { latitude = 6.5, longitude = 3.4 });
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Location_NoActiveOrder_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.PutAsJsonAsync("/api/v1/riders/me/location", new { latitude = 6.5, longitude = 3.4 });
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "NO_ACTIVE_ORDER");
    }

    [Fact]
    public async Task Location_InvalidLatitude_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.PutAsJsonAsync("/api/v1/riders/me/location", new { latitude = 91.0, longitude = 3.4 });
        await ApiAssert.HasValidationErrorAsync(response, "Latitude");
    }

    [Fact]
    public async Task Location_InvalidLongitude_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.PutAsJsonAsync("/api/v1/riders/me/location", new { latitude = 6.5, longitude = 181.0 });
        await ApiAssert.HasValidationErrorAsync(response, "Longitude");
    }

    [Fact]
    public async Task History_InvalidStatus_ReturnsBadRequest()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.GetAsync("/api/v1/riders/me/history?status=not_real");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_HISTORY_STATUS");
    }

    [Fact]
    public async Task History_FromAfterTo_ReturnsBadRequest()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.GetAsync("/api/v1/riders/me/history?from=2026-01-02T00:00:00Z&to=2026-01-01T00:00:00Z");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_DATE_RANGE");
    }

    [Fact]
    public async Task Earnings_FromAfterTo_ReturnsBadRequest()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.GetAsync("/api/v1/riders/me/earnings?from=2026-01-02T00:00:00Z&to=2026-01-01T00:00:00Z");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_DATE_RANGE");
    }

    [Fact]
    public async Task History_RiderNotRegistered_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());
        var response = await client.GetAsync("/api/v1/riders/me/history");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Earnings_RiderNotRegistered_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());
        var response = await client.GetAsync("/api/v1/riders/me/earnings");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task History_PageSizeAboveMax_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.GetAsync("/api/v1/riders/me/history?pageSize=101");
        await ApiAssert.HasValidationErrorAsync(response, "PageSize");
    }

    [Fact]
    public async Task Availability_MissingBody_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.PutAsJsonAsync("/api/v1/riders/me/availability", new { });
        await ApiAssert.HasValidationErrorAsync(response, "IsAvailable");
    }

    [Fact]
    public async Task Location_MissingLatitude_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub);
        using var client = _factory.CreateClient();
        AuthRider(client, sub);
        var response = await client.PutAsJsonAsync("/api/v1/riders/me/location", new { longitude = 3.4 });
        await ApiAssert.HasValidationErrorAsync(response, "Latitude");
    }
}
