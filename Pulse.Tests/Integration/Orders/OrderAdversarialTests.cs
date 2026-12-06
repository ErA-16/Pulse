using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pulse.Admin;
using Pulse.Auth;
using Pulse.Common;
using Pulse.Data;
using Pulse.Dispatch;
using Pulse.Orders;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Orders;

[Collection("Database")]
public sealed class OrderAdversarialTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private PulseWebAppFactory _factory = null!;

    public OrderAdversarialTests(DatabaseFixture database)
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

    private static void Auth(HttpClient client, Guid hospitalId, string user = "hospital-owner")
    {
        client.DefaultRequestHeaders.Add("X-Test-Authenticated", "true");
        client.DefaultRequestHeaders.Add("X-Test-Sub", Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add("X-Test-User", user);
        client.DefaultRequestHeaders.Add("X-Test-HospitalId", hospitalId.ToString());
        client.DefaultRequestHeaders.Add("X-Test-Roles", "hospital");
    }

    private static void AuthRider(HttpClient client, Guid keycloakUserId, string user = "rider-user")
    {
        client.DefaultRequestHeaders.Add("X-Test-Authenticated", "true");
        client.DefaultRequestHeaders.Add("X-Test-Sub", keycloakUserId.ToString());
        client.DefaultRequestHeaders.Add("X-Test-User", user);
        client.DefaultRequestHeaders.Add("X-Test-Roles", "rider");
    }

    private static StringContent Json(string json)
        => new(json, Encoding.UTF8, "application/json");

    private async Task<(Hospital hospital, Site hospitalSite, Site publicSite)> SeedHospitalWithSitesAsync(
        string email = "owner@test.com",
        string hospitalName = "Test Hospital")
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db, email: email, name: hospitalName);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id, name: "Hospital Site", type: SiteType.Hospital);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public Lab", type: SiteType.Lab, latitude: 6.6, longitude: 3.5);
        return (hospital, hospitalSite, publicSite);
    }

    private static string ValidCreateBody(Guid pickupSiteId, Guid dropoffSiteId)
        => JsonSerializer.Serialize(new
        {
            pickupSiteId,
            dropoffSiteId,
            priority = "routine",
            sampleType = "blood"
        });

    [Fact]
    public async Task Quote_ReturnsAllPrioritiesWithoutCreatingOrder()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync(
            $"/api/v1/orders/quote?pickupSiteId={publicSite.Id}&dropoffSiteId={hospitalSite.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var options = document.RootElement.GetProperty("options");
        Assert.Equal(3, options.GetArrayLength());
        Assert.Equal("routine", options[0].GetProperty("priority").GetString());
        Assert.Equal("urgent", options[1].GetProperty("priority").GetString());
        Assert.Equal("stat", options[2].GetProperty("priority").GetString());
        Assert.True(options[0].GetProperty("price").GetDecimal() < options[1].GetProperty("price").GetDecimal());
        Assert.True(options[1].GetProperty("price").GetDecimal() < options[2].GetProperty("price").GetDecimal());
        Assert.Equal(1440, options[0].GetProperty("deadlineMinutes").GetInt32());
        Assert.Equal(240, options[1].GetProperty("deadlineMinutes").GetInt32());
        Assert.Equal(90, options[2].GetProperty("deadlineMinutes").GetInt32());
        Assert.Equal(0, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task Quote_MissingSiteIds_ReturnsValidationError()
    {
        var (hospital, _, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync("/api/v1/orders/quote");

        await ApiAssert.HasValidationErrorAsync(response, "pickupSiteId", "dropoffSiteId");
        Assert.Equal(0, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task Quote_SamePickupAndDropoff_ReturnsRuleViolation()
    {
        var (hospital, hospitalSite, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync(
            $"/api/v1/orders/quote?pickupSiteId={hospitalSite.Id}&dropoffSiteId={hospitalSite.Id}");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.UnprocessableContent, "DELIVERY_SITES_IDENTICAL");
        Assert.Equal(0, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task Create_MissingIdempotencyKey_ReturnsBadRequest()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.PostAsync("/api/v1/orders",
            Json(ValidCreateBody(hospitalSite.Id, publicSite.Id)));

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "MISSING_IDEMPOTENCY_KEY");
        Assert.Equal(0, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task Create_IdempotencyKeyTooLong_ReturnsBadRequest()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", new string('a', 129));

        var response = await client.PostAsync("/api/v1/orders",
            Json(ValidCreateBody(hospitalSite.Id, publicSite.Id)));

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "IDEMPOTENCY_KEY_TOO_LONG");
        Assert.Equal(0, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task Create_SamePickupAndDropoff_ReturnsRuleViolation()
    {
        var (hospital, hospitalSite, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "same-site-key");

        var response = await client.PostAsync("/api/v1/orders",
            Json(ValidCreateBody(hospitalSite.Id, hospitalSite.Id)));

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.UnprocessableContent, "DELIVERY_SITES_IDENTICAL");
        Assert.Equal(0, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task Create_HospitalWithoutOwnSite_ReturnsRuleViolation()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db, email: "nosite@test.com");
        var publicSiteA = await TestData.SeedSiteAsync(db, null, name: "Lab A", latitude: 6.6, longitude: 3.5);
        var publicSiteB = await TestData.SeedSiteAsync(db, null, name: "Lab B", latitude: 6.7, longitude: 3.6);

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "no-hospital-site");

        var response = await client.PostAsync("/api/v1/orders",
            Json(ValidCreateBody(publicSiteA.Id, publicSiteB.Id)));

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.UnprocessableContent, "HOSPITAL_SITE_REQUIRED");
        Assert.Equal(0, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task Create_OtherSiteBelongsToAnotherHospital_ReturnsRuleViolation()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospitalA = await TestData.SeedHospitalAsync(db, email: "a@test.com", name: "Hospital A");
        var hospitalB = await TestData.SeedHospitalAsync(db, email: "b@test.com", name: "Hospital B");
        var siteA = await TestData.SeedSiteAsync(db, hospitalA.Id, name: "Site A");
        var siteB = await TestData.SeedSiteAsync(db, hospitalB.Id, name: "Site B", latitude: 6.6, longitude: 3.5);

        using var client = _factory.CreateClient();
        Auth(client, hospitalA.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "other-hospital-site");

        var response = await client.PostAsync("/api/v1/orders",
            Json(ValidCreateBody(siteA.Id, siteB.Id)));

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.UnprocessableContent, "SITE_NOT_ALLOWED");
        Assert.Equal(0, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task Create_IdempotencyKeyReusedWithDifferentBody_ReturnsConflict()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        await using var db = DbAssert.CreateContext(_database);
        var otherPublic = await TestData.SeedSiteAsync(db, null, name: "Other Lab", latitude: 6.8, longitude: 3.7);

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "reused-key");

        var first = await client.PostAsync("/api/v1/orders",
            Json(ValidCreateBody(hospitalSite.Id, publicSite.Id)));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsync("/api/v1/orders",
            Json(ValidCreateBody(hospitalSite.Id, otherPublic.Id)));

        await ApiAssert.HasErrorAsync(second, HttpStatusCode.Conflict, "IDEMPOTENCY_KEY_REUSED");
        Assert.Equal(1, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task Create_IdempotencyReplaySameBody_ReturnsOkAndNoDuplicate()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "replay-key");
        var body = Json(ValidCreateBody(hospitalSite.Id, publicSite.Id));

        var first = await client.PostAsync("/api/v1/orders", body);
        var second = await client.PostAsync("/api/v1/orders", Json(ValidCreateBody(hospitalSite.Id, publicSite.Id)));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(1, await DbAssert.CountAsync<Order>(_database));
        Assert.Equal(1, await DbAssert.CountAsync<OutboxMessage>(_database, m => m.EventName == "order.created"));
    }

    [Fact]
    public async Task Create_MissingRequiredFields_ReturnsValidationError()
    {
        var (hospital, _, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "missing-fields");

        var response = await client.PostAsync("/api/v1/orders", Json("{}"));

        await ApiAssert.HasValidationErrorAsync(response, "PickupSiteId", "DropoffSiteId", "Priority", "SampleType");
        Assert.Equal(0, await DbAssert.CountAsync<Order>(_database));
    }

    [Fact]
    public async Task GetById_OtherHospital_ReturnsNotFound()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospitalA = await TestData.SeedHospitalAsync(db, email: "a@test.com", name: "A");
        var hospitalB = await TestData.SeedHospitalAsync(db, email: "b@test.com", name: "B");
        var siteA = await TestData.SeedSiteAsync(db, hospitalA.Id);
        var sitePublic = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var order = await TestData.SeedOrderAsync(db, hospitalA.Id, siteA.Id, sitePublic.Id);

        using var client = _factory.CreateClient();
        Auth(client, hospitalB.Id);

        var response = await client.GetAsync($"/api/v1/orders/{order.Id}");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "ORDER_NOT_FOUND");
    }

    [Fact]
    public async Task GetTracking_OtherHospital_ReturnsNotFound()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospitalA = await TestData.SeedHospitalAsync(db, email: "a@test.com", name: "A");
        var hospitalB = await TestData.SeedHospitalAsync(db, email: "b@test.com", name: "B");
        var siteA = await TestData.SeedSiteAsync(db, hospitalA.Id);
        var sitePublic = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var order = await TestData.SeedOrderAsync(db, hospitalA.Id, siteA.Id, sitePublic.Id);

        using var client = _factory.CreateClient();
        Auth(client, hospitalB.Id);

        var response = await client.GetAsync($"/api/v1/orders/{order.Id}/tracking");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "ORDER_NOT_FOUND");
    }

    [Fact]
    public async Task Cancel_OtherHospital_ReturnsNotFound()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospitalA = await TestData.SeedHospitalAsync(db, email: "a@test.com", name: "A");
        var hospitalB = await TestData.SeedHospitalAsync(db, email: "b@test.com", name: "B");
        var siteA = await TestData.SeedSiteAsync(db, hospitalA.Id);
        var sitePublic = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var order = await TestData.SeedOrderAsync(db, hospitalA.Id, siteA.Id, sitePublic.Id);

        using var client = _factory.CreateClient();
        Auth(client, hospitalB.Id);

        var response = await client.PostAsync($"/api/v1/orders/{order.Id}/cancel", null);

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "ORDER_NOT_FOUND");
    }

    [Fact]
    public async Task List_InvalidStatusFilter_ReturnsBadRequest()
    {
        var (hospital, _, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync("/api/v1/orders?status=not_a_status");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_STATUS");
    }

    [Fact]
    public async Task List_FromAfterTo_ReturnsBadRequest()
    {
        var (hospital, _, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync("/api/v1/orders?from=2026-01-02T00:00:00Z&to=2026-01-01T00:00:00Z");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_DATE_RANGE");
    }

    [Fact]
    public async Task List_PageBelowOne_ReturnsValidationProblem()
    {
        var (hospital, _, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync("/api/v1/orders?page=0");

        await ApiAssert.HasValidationErrorAsync(response, "page");
    }

    [Fact]
    public async Task List_PageSizeAboveMax_ReturnsValidationProblem()
    {
        var (hospital, _, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync("/api/v1/orders?pageSize=101");

        await ApiAssert.HasValidationErrorAsync(response, "pageSize");
    }

    [Fact]
    public async Task Cancel_NoActiveCancellationRule_ReturnsServiceUnavailable()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id, status: OrderStatus.Accepted);

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.PostAsync($"/api/v1/orders/{order.Id}/cancel", null);

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.ServiceUnavailable, "CANCELLATION_UNAVAILABLE");
    }

    [Fact]
    public async Task UpdateStatus_DeliveryFailedWithoutReason_ReturnsBadRequest()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.PickedUp, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new
        {
            status = "delivery_failed"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "DELIVERY_FAILED_REASON_REQUIRED");
    }

    [Fact]
    public async Task UpdateStatus_InvalidTransition_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.Accepted, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new
        {
            status = "delivered"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ORDER_STATUS_INVALID");
    }

    [Fact]
    public async Task UpdateStatus_OrderNotAssignedToRider_ReturnsNotFound()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var otherRiderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, email: "r1@test.com", phoneNumber: "08000000001");
        await TestData.SeedRiderAsync(db, otherRiderSub, email: "r2@test.com", phoneNumber: "08000000002");
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.Accepted, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, otherRiderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new
        {
            status = "picked_up"
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "ORDER_NOT_FOUND");
    }
    [Fact]
    public async Task Cancel_DeliveredOrder_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.Delivered, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.PostAsync($"/api/v1/orders/{order.Id}/cancel", null);

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ORDER_CANNOT_BE_CANCELLED");
    }

    [Fact]
    public async Task Cancel_DeliveryFailedOrder_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.DeliveryFailed, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.PostAsync($"/api/v1/orders/{order.Id}/cancel", null);

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ORDER_CANNOT_BE_CANCELLED");
    }

    [Fact]
    public async Task Cancel_AlreadyCancelled_ReplaysStoredResponse()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id, status: OrderStatus.Cancelled);
        db.OrderEvents.Add(new OrderEvent
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            CreatedAt = DateTimeOffset.UtcNow,
            Actor = "test",
            FromStatus = OrderStatus.Pending,
            ToStatus = OrderStatus.Cancelled,
            Fee = 0m,
            RuleVersion = null
        });
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.PostAsync($"/api/v1/orders/{order.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("cancelled", json.GetProperty("status").GetString());
        Assert.Equal(0m, json.GetProperty("fee").GetDecimal());
    }

    [Fact]
    public async Task UpdateStatus_MissingStatus_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.Accepted, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new { reason = "x" });

        await ApiAssert.HasValidationErrorAsync(response, "Status");
    }
    [Fact]
    public async Task UpdateStatus_UnsupportedStatus_ReturnsBadRequest()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.Accepted, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new { status = "pending" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "ORDER_STATUS_NOT_SUPPORTED");
    }

    [Fact]
    public async Task UpdateStatus_RiderNotRegistered_ReturnsForbidden()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id, status: OrderStatus.Accepted);

        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new { status = "picked_up" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task Create_PickupSiteNotFound_ReturnsRuleViolation()
    {
        var (hospital, _, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "missing-pickup");

        var response = await client.PostAsync("/api/v1/orders",
            Json(ValidCreateBody(Guid.NewGuid(), publicSite.Id)));

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.UnprocessableContent, "PICKUP_SITE_NOT_FOUND");
    }

    [Fact]
    public async Task Create_DropoffSiteNotFound_ReturnsRuleViolation()
    {
        var (hospital, hospitalSite, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "missing-dropoff");

        var response = await client.PostAsync("/api/v1/orders",
            Json(ValidCreateBody(hospitalSite.Id, Guid.NewGuid())));

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.UnprocessableContent, "DROPOFF_SITE_NOT_FOUND");
    }

    [Fact]
    public async Task Create_ConcurrentSameIdempotencyKey_CreatesSingleOrder()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        var body = ValidCreateBody(hospitalSite.Id, publicSite.Id);

        var responses = await ConcurrencyHelper.RunAsync(2, async _ =>
        {
            using var client = _factory.CreateClient();
            Auth(client, hospital.Id, $"hospital-{Guid.NewGuid():N}");
            client.DefaultRequestHeaders.Add("Idempotency-Key", "concurrent-key");
            return await client.PostAsync("/api/v1/orders", Json(body));
        });

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        Assert.Equal(1, await DbAssert.CountAsync<Order>(_database));
        Assert.Equal(1, await DbAssert.CountAsync<OutboxMessage>(_database, m => m.EventName == "order.created"));
    }

    [Fact]
    public async Task UpdateStatus_UnapprovedRider_ReturnsForbidden()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, approvalStatus: RiderApprovalStatus.Pending, isAvailable: false);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id, status: OrderStatus.Accepted, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new { status = "picked_up" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task UpdateStatus_DeliveryFailedReasonTooLong_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id, status: OrderStatus.InTransit, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new { status = "delivery_failed", reason = new string('x', 257) });

        await ApiAssert.HasValidationErrorAsync(response, "Reason");
    }

    [Fact]
    public async Task UpdateStatus_CancelledOrder_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id, status: OrderStatus.Cancelled, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/status", new { status = "picked_up" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "ORDER_STATUS_INVALID");
    }

    [Fact]
    public async Task Create_WhitespaceIdempotencyKey_ReturnsBadRequest()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "   ");

        var response = await client.PostAsync("/api/v1/orders", Json(ValidCreateBody(hospitalSite.Id, publicSite.Id)));

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "MISSING_IDEMPOTENCY_KEY");
    }

    [Fact]
    public async Task Create_IdempotencyKeyAtMaxLength_Succeeds()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", new string('k', 128));

        var response = await client.PostAsync("/api/v1/orders", Json(ValidCreateBody(hospitalSite.Id, publicSite.Id)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_IdempotencyKeyOverMaxLength_ReturnsBadRequest()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", new string('k', 129));

        var response = await client.PostAsync("/api/v1/orders", Json(ValidCreateBody(hospitalSite.Id, publicSite.Id)));

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "IDEMPOTENCY_KEY_TOO_LONG");
    }

    [Fact]
    public async Task Create_InvalidEnumString_ReturnsBadRequest()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "bad-enum");

        var body = ValidCreateBody(hospitalSite.Id, publicSite.Id).Replace("\"routine\"", "\"tomorrow\"");
        var response = await client.PostAsync("/api/v1/orders", Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_NumericEnum_ReturnsBadRequest()
    {
        var (hospital, hospitalSite, publicSite) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "numeric-enum");

        var body = ValidCreateBody(hospitalSite.Id, publicSite.Id).Replace("\"routine\"", "1");
        var response = await client.PostAsync("/api/v1/orders", Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_EmptyBody_ReturnsValidationError()
    {
        var (hospital, _, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);
        client.DefaultRequestHeaders.Add("Idempotency-Key", "empty-body");

        var response = await client.PostAsync("/api/v1/orders", Json("{}"));

        await ApiAssert.HasValidationErrorAsync(response, "PickupSiteId");
    }

    [Fact]
    public async Task ListOrders_PageBeyondRange_ReturnsEmptyItems()
    {
        var (hospital, _, _) = await SeedHospitalWithSitesAsync();
        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync("/api/v1/orders?page=999&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task GetById_PickedUpOrder_IncludesRiderPhoneNumber()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, displayName: "Chioma Okafor", phoneNumber: "+2348000000042");
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.PickedUp, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync($"/api/v1/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("+2348000000042", json.GetProperty("riderPhoneNumber").GetString());
        Assert.Equal("Chioma Okafor", json.GetProperty("riderDisplayName").GetString());
    }

    [Fact]
    public async Task GetById_DeliveredOrder_HidesRiderPhoneNumber()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, phoneNumber: "+2348000000042");
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.Delivered, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.GetAsync($"/api/v1/orders/{order.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, json.GetProperty("riderPhoneNumber").ValueKind);
    }

    [Fact]
    public async Task ReportTemperature_InRange_StoresReadingWithoutFlag()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.InTransit, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/temperature",
            new { temperatureC = 4.5m, readingId = "reading-in-range" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(4.5m, json.GetProperty("latestTemperatureC").GetDecimal());
        Assert.False(json.GetProperty("isFlagged").GetBoolean());
        Assert.Equal(1, await DbAssert.CountAsync<TemperatureReading>(_database, r => r.OrderId == order.Id));
        Assert.Equal(0, await DbAssert.CountAsync<OutboxMessage>(_database, m => m.EventName == "order.sample_flagged"));
    }

    [Fact]
    public async Task ReportTemperature_OutOfRange_FlagsOrderOnceAndStaysFlagged()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.InTransit, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var flagged = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/temperature",
            new { temperatureC = 9.4m, readingId = "reading-flagged" });
        var normal = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/temperature",
            new { temperatureC = 4.5m, readingId = "reading-after-flag" });

        Assert.Equal(HttpStatusCode.OK, flagged.StatusCode);
        Assert.Equal(HttpStatusCode.OK, normal.StatusCode);
        var json = await normal.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("isFlagged").GetBoolean());
        Assert.Equal(4.5m, json.GetProperty("latestTemperatureC").GetDecimal());
        Assert.Equal(2, await DbAssert.CountAsync<TemperatureReading>(_database, r => r.OrderId == order.Id));
        Assert.Equal(1, await DbAssert.CountAsync<OutboxMessage>(_database, m => m.EventName == "order.sample_flagged"));
    }

    [Fact]
    public async Task ReportTemperature_DuplicateReadingId_ReplaysWithoutDuplicateEffect()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.InTransit, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var body = new { temperatureC = 9.4m, readingId = "reading-duplicate" };
        var first = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/temperature", body);
        var second = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/temperature", body);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(1, await DbAssert.CountAsync<TemperatureReading>(_database, r => r.ReadingId == "reading-duplicate"));
        Assert.Equal(1, await DbAssert.CountAsync<OutboxMessage>(_database, m => m.EventName == "order.sample_flagged"));
    }

    [Fact]
    public async Task ReportTemperature_NotAssignedToRider_ReturnsNotFound()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.InTransit);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/temperature",
            new { temperatureC = 4.5m, readingId = "reading-other-rider" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "ORDER_NOT_FOUND");
        Assert.Equal(0, await DbAssert.CountAsync<TemperatureReading>(_database));
        Assert.NotNull(rider);
    }

    [Fact]
    public async Task ReportTemperature_InvalidStage_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.Accepted, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        AuthRider(client, riderSub);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/temperature",
            new { temperatureC = 4.5m, readingId = "reading-invalid-stage" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "TEMPERATURE_NOT_ALLOWED");
    }

    [Fact]
    public async Task DecideSample_RejectWithoutReason_ReturnsBadRequest()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.InTransit, assignedRiderId: rider.Id);
        order.IsFlagged = true;
        order.LatestTemperatureC = 9.4m;
        order.FlaggedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/sample-decision",
            new { decision = "rejected" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "REJECT_REASON_REQUIRED");
    }

    [Fact]
    public async Task DecideSample_UnflaggedOrder_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.InTransit, assignedRiderId: rider.Id);

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/sample-decision",
            new { decision = "accepted" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "SAMPLE_NOT_FLAGGED");
    }

    [Fact]
    public async Task DecideSample_Accepted_StoresDecisionAndOutbox()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.InTransit, assignedRiderId: rider.Id);
        order.IsFlagged = true;
        order.LatestTemperatureC = 9.4m;
        order.FlaggedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/sample-decision",
            new { decision = "accepted" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("accepted", json.GetProperty("sampleDecision").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("sampleDecisionReason").ValueKind);
        Assert.Equal(1, await DbAssert.CountAsync<OutboxMessage>(_database, m => m.EventName == "sample.accepted"));
    }

    [Fact]
    public async Task DecideSample_Rejected_StoresReasonAndNotifiesRiderThroughOutbox()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.InTransit, assignedRiderId: rider.Id);
        order.IsFlagged = true;
        order.LatestTemperatureC = 1.5m;
        order.FlaggedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/sample-decision",
            new { decision = "rejected", reason = "Cold chain broken" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("rejected", json.GetProperty("sampleDecision").GetString());
        Assert.Equal("Cold chain broken", json.GetProperty("sampleDecisionReason").GetString());
        Assert.Equal(1, await DbAssert.CountAsync<OutboxMessage>(_database, m => m.EventName == "sample.rejected"));
    }

    [Fact]
    public async Task DecideSample_DifferentSecondDecision_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var hospitalSite = await TestData.SeedSiteAsync(db, hospital.Id);
        var publicSite = await TestData.SeedSiteAsync(db, null, name: "Public", latitude: 6.6, longitude: 3.5);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, hospitalSite.Id, publicSite.Id,
            status: OrderStatus.InTransit, assignedRiderId: rider.Id);
        order.IsFlagged = true;
        order.LatestTemperatureC = 9.4m;
        order.FlaggedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        Auth(client, hospital.Id);

        var accepted = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/sample-decision",
            new { decision = "accepted" });
        var rejected = await client.PostAsJsonAsync($"/api/v1/orders/{order.Id}/sample-decision",
            new { decision = "rejected", reason = "Changed mind" });

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        await ApiAssert.HasErrorAsync(rejected, HttpStatusCode.Conflict, "SAMPLE_DECISION_ALREADY_MADE");
        Assert.Equal(1, await DbAssert.CountAsync<OutboxMessage>(_database, m => m.EventName == "sample.accepted"));
    }
}

