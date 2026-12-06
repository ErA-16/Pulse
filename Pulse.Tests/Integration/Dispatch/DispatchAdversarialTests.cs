using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pulse.Auth;
using Pulse.Common;
using Pulse.Data;
using Pulse.Dispatch;
using Pulse.Orders;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Dispatch;

[Collection("Database")]
public sealed class DispatchAdversarialTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private PulseWebAppFactory _factory = null!;

    public DispatchAdversarialTests(DatabaseFixture database)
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

    private static void AuthRider(HttpClient client, Guid keycloakUserId, string user = "rider-user")
    {
        client.DefaultRequestHeaders.Add("X-Test-Authenticated", "true");
        client.DefaultRequestHeaders.Add("X-Test-Sub", keycloakUserId.ToString());
        client.DefaultRequestHeaders.Add("X-Test-User", user);
        client.DefaultRequestHeaders.Add("X-Test-Roles", "rider");
    }

    private async Task<(Order order, Rider rider, Offer offer)> SeedOfferedOrderAsync(OfferStatus offerStatus = OfferStatus.Open, DateTimeOffset? expiresAt = null)
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, isAvailable: true);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id, status: OrderStatus.Offered);
        var now = DateTimeOffset.UtcNow;
        var createdAt = now.AddMinutes(-10);
        var resolvedExpiresAt = expiresAt ?? now.AddMinutes(5);
        if (resolvedExpiresAt <= createdAt) createdAt = resolvedExpiresAt.AddMinutes(-1);
        var offer = new Offer
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            RiderId = rider.Id,
            Status = offerStatus,
            CreatedAt = createdAt,
            ExpiresAt = resolvedExpiresAt,
            RespondedAt = offerStatus == OfferStatus.Open ? null : now
        };
        db.Offers.Add(offer);
        await db.SaveChangesAsync();
        return (order, rider, offer);
    }

    [Fact]
    public async Task Accept_OfferNotFound_ReturnsNotFound()
    {
        await using var db = DbAssert.CreateContext(_database);
        var riderSub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, riderSub);
        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);
        var response = await client.PostAsync($"/api/v1/offers/{Guid.NewGuid()}/accept", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "OFFER_NOT_FOUND");
    }

    [Fact]
    public async Task Accept_OfferBelongsToAnotherRider_ReturnsNotFound()
    {
        var (_, _, offer) = await SeedOfferedOrderAsync();
        await using var db = DbAssert.CreateContext(_database);
        var otherSub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, otherSub, email: "other@test.com", phoneNumber: "08000000009");
        using var client = _factory.CreateClient();
        AuthRider(client, otherSub);
        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/accept", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "OFFER_NOT_FOUND");
    }

    [Fact]
    public async Task Accept_ExpiredOffer_ReturnsConflict()
    {
        var (_, rider, offer) = await SeedOfferedOrderAsync();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE offers SET \"CreatedAt\" = '1999-01-01T00:00:00Z'::timestamptz, \"ExpiresAt\" = '2000-01-01T00:00:00Z'::timestamptz WHERE \"Id\" = {0}", offer.Id);
        }
        using var client = _factory.CreateClient();
        AuthRider(client, rider.KeycloakUserId);
        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/accept", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "OFFER_EXPIRED");
    }

    [Fact]
    public async Task Accept_DeclinedOffer_ReturnsConflict()
    {
        var (_, rider, offer) = await SeedOfferedOrderAsync(offerStatus: OfferStatus.Declined);
        using var client = _factory.CreateClient();
        AuthRider(client, rider.KeycloakUserId);
        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/accept", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "OFFER_NOT_OPEN");
    }

    [Fact]
    public async Task Decline_OfferNotFound_ReturnsNotFound()
    {
        await using var db = DbAssert.CreateContext(_database);
        var riderSub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, riderSub);
        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);
        var response = await client.PostAsync($"/api/v1/offers/{Guid.NewGuid()}/decline", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "OFFER_NOT_FOUND");
    }

    [Fact]
    public async Task Decline_ExpiredOffer_ReturnsConflict()
    {
        var (_, rider, offer) = await SeedOfferedOrderAsync();
        await using (var db = DbAssert.CreateContext(_database))
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE offers SET \"CreatedAt\" = '1999-01-01T00:00:00Z'::timestamptz, \"ExpiresAt\" = '2000-01-01T00:00:00Z'::timestamptz WHERE \"Id\" = {0}", offer.Id);
        }
        using var client = _factory.CreateClient();
        AuthRider(client, rider.KeycloakUserId);
        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/decline", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "OFFER_EXPIRED");
    }

    [Fact]
    public async Task Decline_AcceptedOffer_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, isAvailable: true);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id, status: OrderStatus.Accepted, assignedRiderId: rider.Id);
        var offer = await TestData.SeedOfferAsync(db, order.Id, rider.Id, OfferStatus.Accepted);
        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);
        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/decline", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "OFFER_NOT_OPEN");
    }

    [Fact]
    public async Task Current_NoOpenOffer_ReturnsNoContent()
    {
        await using var db = DbAssert.CreateContext(_database);
        var riderSub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, riderSub);
        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);
        var response = await client.GetAsync("/api/v1/offers/current");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Current_RiderNotRegistered_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());
        var response = await client.GetAsync("/api/v1/offers/current");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Accept_RiderWithActiveOrder_ReturnsConflict()
    {
        var (_, rider, offer) = await SeedOfferedOrderAsync();
        await using (var db = DbAssert.CreateContext(_database))
        {
            var hospital = await TestData.SeedHospitalAsync(db, email: "h2@test.com", name: "H2");
            var hs = await TestData.SeedSiteAsync(db, hospital.Id, name: "HS2");
            var ps = await TestData.SeedSiteAsync(db, null, name: "PS2", latitude: 6.7, longitude: 3.6);
            await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Accepted, assignedRiderId: rider.Id);
        }
        using var client = _factory.CreateClient();
        AuthRider(client, rider.KeycloakUserId);
        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/accept", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "RIDER_BUSY");
    }

    [Fact]
    public async Task Dispatch_DoesNotOfferToUnavailableRider()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hs = await TestData.SeedSiteAsync(db, hospital.Id);
        var ps = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        await TestData.SeedRiderAsync(db, riderSub, isAvailable: false);
        await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Pending);
        using var scope = _factory.Services.CreateScope();
        var dispatch = scope.ServiceProvider.GetRequiredService<DispatchService>();
        await dispatch.RunOnceAsync(CancellationToken.None);
        Assert.Equal(0, await DbAssert.CountAsync<Offer>(_database));
    }

    [Fact]
    public async Task Dispatch_DoesNotOfferToRiderWithOpenOffer()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hs = await TestData.SeedSiteAsync(db, hospital.Id);
        var ps = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, isAvailable: true);
        var order1 = await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Offered);
        var order2 = await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Pending);
        await TestData.SeedOfferAsync(db, order1.Id, rider.Id, OfferStatus.Open);
        using var scope = _factory.Services.CreateScope();
        var dispatch = scope.ServiceProvider.GetRequiredService<DispatchService>();
        await dispatch.RunOnceAsync(CancellationToken.None);
        Assert.Equal(0, await DbAssert.CountAsync<Offer>(_database, o => o.OrderId == order2.Id));
    }

    [Fact]
    public async Task Accept_RiderNotRegistered_ReturnsForbidden()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hs = await TestData.SeedSiteAsync(db, hospital.Id);
        var ps = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var otherSub = Guid.NewGuid();
        var otherRider = await TestData.SeedRiderAsync(db, otherSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Offered, assignedRiderId: otherRider.Id);
        var offer = await TestData.SeedOfferAsync(db, order.Id, otherRider.Id, OfferStatus.Open);
        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());

        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/accept", null);

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Decline_RiderNotRegistered_ReturnsForbidden()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hs = await TestData.SeedSiteAsync(db, hospital.Id);
        var ps = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var otherSub = Guid.NewGuid();
        var otherRider = await TestData.SeedRiderAsync(db, otherSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Offered, assignedRiderId: otherRider.Id);
        var offer = await TestData.SeedOfferAsync(db, order.Id, otherRider.Id, OfferStatus.Open);
        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());

        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/decline", null);

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Decline_AlreadyDeclined_ReturnsOk()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hs = await TestData.SeedSiteAsync(db, hospital.Id);
        var ps = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Offered, assignedRiderId: rider.Id);
        var offer = await TestData.SeedOfferAsync(db, order.Id, rider.Id, OfferStatus.Declined);
        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/decline", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Accept_OrderAlreadyTaken_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hs = await TestData.SeedSiteAsync(db, hospital.Id);
        var ps = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var rider1Sub = Guid.NewGuid();
        var rider1 = await TestData.SeedRiderAsync(db, rider1Sub);
        var rider2Sub = Guid.NewGuid();
        var rider2 = await TestData.SeedRiderAsync(db, rider2Sub, email: "rider2@test.com", phoneNumber: "08000000004");
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Accepted, assignedRiderId: rider1.Id);
        var offer = await TestData.SeedOfferAsync(db, order.Id, rider2.Id, OfferStatus.Open);
        using var client = _factory.CreateClient();
        AuthRider(client, rider2Sub);

        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/accept", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Accept_CancelledOrder_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hs = await TestData.SeedSiteAsync(db, hospital.Id);
        var ps = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hs.Id, ps.Id, status: OrderStatus.Cancelled, assignedRiderId: rider.Id);
        var offer = await TestData.SeedOfferAsync(db, order.Id, rider.Id, OfferStatus.Open);
        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsync($"/api/v1/offers/{offer.Id}/accept", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
