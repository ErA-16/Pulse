using System.Net;
using System.Net.Http.Json;
using Pulse.Admin;
using Pulse.Orders;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Auth;

[Collection("Database")]
public sealed class AuthorizationMatrixTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private PulseWebAppFactory _factory = null!;

    public AuthorizationMatrixTests(DatabaseFixture database)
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
    public async Task OrdersEndpoints_Unauthenticated_ReturnUnauthorized()
    {
        using var client = _factory.CreateClient();
        var id = Guid.NewGuid();

        await ApiAssert.HasErrorAsync(await client.PostAsJsonAsync("/api/v1/orders", new { }), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/orders"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync($"/api/v1/orders/{id}"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync($"/api/v1/orders/{id}/tracking"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.PostAsync($"/api/v1/orders/{id}/cancel", null), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.PostAsJsonAsync($"/api/v1/orders/{id}/status", new { status = "picked_up" }), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task OrdersEndpoints_WrongRole_ReturnForbidden()
    {
        var id = Guid.NewGuid();
        using var riderClient = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(riderClient, "rider", sub: Guid.NewGuid());

        await ApiAssert.HasErrorAsync(await riderClient.PostAsJsonAsync("/api/v1/orders", new { }), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await riderClient.GetAsync("/api/v1/orders"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await riderClient.GetAsync($"/api/v1/orders/{id}"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await riderClient.GetAsync($"/api/v1/orders/{id}/tracking"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await riderClient.PostAsync($"/api/v1/orders/{id}/cancel", null), HttpStatusCode.Forbidden, "FORBIDDEN");

        using var hospitalClient = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(hospitalClient, "hospital", sub: Guid.NewGuid(), hospitalId: Guid.NewGuid());
        await ApiAssert.HasErrorAsync(await hospitalClient.PostAsJsonAsync($"/api/v1/orders/{id}/status", new { status = "picked_up" }), HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task OfferEndpoints_Unauthenticated_ReturnUnauthorized()
    {
        using var client = _factory.CreateClient();
        var id = Guid.NewGuid();

        await ApiAssert.HasErrorAsync(await client.PostAsync($"/api/v1/offers/{id}/accept", null), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.PostAsync($"/api/v1/offers/{id}/decline", null), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/offers/current"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task OfferEndpoints_WrongRole_ReturnForbidden()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: Guid.NewGuid());
        var id = Guid.NewGuid();

        await ApiAssert.HasErrorAsync(await client.PostAsync($"/api/v1/offers/{id}/accept", null), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PostAsync($"/api/v1/offers/{id}/decline", null), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/offers/current"), HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task RiderEndpoints_Unauthenticated_ReturnUnauthorized()
    {
        using var client = _factory.CreateClient();

        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/riders/me"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/riders/me/history"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/riders/me/earnings"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.PutAsJsonAsync("/api/v1/riders/me/availability", new { isAvailable = true }), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.PutAsJsonAsync("/api/v1/riders/me/location", new { latitude = 6.5, longitude = 3.4 }), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task RiderEndpoints_WrongRole_ReturnForbidden()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: Guid.NewGuid());

        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/riders/me"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/riders/me/history"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/riders/me/earnings"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PutAsJsonAsync("/api/v1/riders/me/availability", new { isAvailable = true }), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PutAsJsonAsync("/api/v1/riders/me/location", new { latitude = 6.5, longitude = 3.4 }), HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task NotificationEndpoints_Unauthenticated_ReturnUnauthorized()
    {
        using var client = _factory.CreateClient();
        var id = Guid.NewGuid();

        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/notifications"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.PostAsync($"/api/v1/notifications/{id}/read", null), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.PostAsync("/api/v1/notifications/read-all", null), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task NotificationEndpoints_AdminRole_ReturnForbidden()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "admin", sub: Guid.NewGuid(), userName: "admin-user");
        var id = Guid.NewGuid();

        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/notifications"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PostAsync($"/api/v1/notifications/{id}/read", null), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PostAsync("/api/v1/notifications/read-all", null), HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task AdminEndpoints_Unauthenticated_ReturnUnauthorized()
    {
        using var client = _factory.CreateClient();
        var id = Guid.NewGuid();

        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/admin/riders"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync($"/api/v1/admin/riders/{id}"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.PostAsync($"/api/v1/admin/riders/{id}/approve", null), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.PostAsJsonAsync($"/api/v1/admin/riders/{id}/reject", new { reason = "x" }), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/admin/orders"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync($"/api/v1/admin/orders/{id}"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/admin/audit"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");
    }

    [Fact]
    public async Task AdminEndpoints_WrongRole_ReturnForbidden()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid(), hospitalId: Guid.NewGuid());
        var id = Guid.NewGuid();

        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/admin/riders"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.GetAsync($"/api/v1/admin/riders/{id}"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PostAsync($"/api/v1/admin/riders/{id}/approve", null), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PostAsJsonAsync($"/api/v1/admin/riders/{id}/reject", new { reason = "x" }), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/admin/orders"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/admin/audit"), HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task NonApprovedRider_RiderEndpoints_ReturnForbidden()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub, approvalStatus: RiderApprovalStatus.Pending, isAvailable: false);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hs = await TestData.SeedSiteAsync(db, hospital.Id);
        var ps = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Accepted);

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "rider", sub: sub, userName: sub.ToString());

        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/riders/me/history"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/riders/me/earnings"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PutAsJsonAsync("/api/v1/riders/me/availability", new { isAvailable = true }), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PutAsJsonAsync("/api/v1/riders/me/location", new { latitude = 6.5, longitude = 3.4 }), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/offers/current"), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new { status = "picked_up" }), HttpStatusCode.Forbidden, "FORBIDDEN");
        await ApiAssert.HasErrorAsync(await client.GetAsync("/api/v1/notifications"), HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task NonApprovedRider_GetMe_ReturnsOk()
    {
        await using var db = DbAssert.CreateContext(_database);
        var sub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, sub, approvalStatus: RiderApprovalStatus.Pending, isAvailable: false);

        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "rider", sub: sub, userName: sub.ToString());

        var response = await client.GetAsync("/api/v1/riders/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
