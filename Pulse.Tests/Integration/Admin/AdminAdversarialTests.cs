using System.Net;
using System.Net.Http.Json;
using Pulse.Admin;
using Pulse.Auth;
using Pulse.Data;
using Pulse.Dispatch;
using Pulse.Orders;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Admin;

[Collection("Database")]
public sealed class AdminAdversarialTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private PulseWebAppFactory _factory = null!;
    public AdminAdversarialTests(DatabaseFixture database) => _database = database;
    public async Task InitializeAsync() { await _database.ResetAsync(); _factory = new PulseWebAppFactory(); }
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static void AuthAdmin(HttpClient client, string user = "admin-user")
    {
        client.DefaultRequestHeaders.Add("X-Test-Authenticated", "true");
        client.DefaultRequestHeaders.Add("X-Test-Sub", Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add("X-Test-User", user);
        client.DefaultRequestHeaders.Add("X-Test-Roles", "admin");
    }

    [Fact]
    public async Task GetOrders_NumericPriority_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/orders?priority=1");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_PRIORITY");
    }

    [Fact]
    public async Task GetOrders_NumericSampleType_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/orders?sampleType=1");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_SAMPLE_TYPE");
    }

    [Fact]
    public async Task ApproveRider_NotFound_ReturnsNotFound()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.PostAsync($"/api/v1/admin/riders/{Guid.NewGuid()}/approve", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "RIDER_NOT_FOUND");
    }

    [Fact]
    public async Task RejectRider_MissingReason_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var rider = await TestData.SeedRiderAsync(db, Guid.NewGuid());
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.PostAsJsonAsync($"/api/v1/admin/riders/{rider.Id}/reject", new { reason = "" });
        var status = (int)response.StatusCode;
        Assert.True(status == 400 || status == 422, $"Unexpected {status}");
    }

    [Fact]
    public async Task GetCancellationRule_NotFound_ReturnsNotFound()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/cancellation-rules/99999");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "CANCELLATION_RULE_NOT_FOUND");
    }

    [Fact]
    public async Task GetAudit_InvalidCursor_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/audit?cursor=0");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_CURSOR");
    }

    [Fact]
    public async Task GetAudit_InvalidActorType_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/audit?actorType=bogus");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_ACTOR_TYPE");
    }

    [Fact]
    public async Task GetOrderEvents_NotFound_ReturnsNotFound()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync($"/api/v1/admin/orders/{Guid.NewGuid()}/events");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "ORDER_NOT_FOUND");
    }
    [Fact]
    public async Task GetRiders_InvalidStatus_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/riders?status=bogus");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_RIDER_STATUS");
    }

    [Fact]
    public async Task GetRiders_InvalidCursor_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/riders?cursor=not-base64-cursor");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_CURSOR");
    }

    [Fact]
    public async Task GetRider_NotFound_ReturnsNotFound()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync($"/api/v1/admin/riders/{Guid.NewGuid()}");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "RIDER_NOT_FOUND");
    }

    [Fact]
    public async Task GetOrders_InvalidStatus_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/orders?status=bogus");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_STATUS");
    }

    [Fact]
    public async Task GetOrders_InvalidDateRange_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/orders?from=2026-01-02T00:00:00Z&to=2026-01-01T00:00:00Z");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_DATE_RANGE");
    }

    [Fact]
    public async Task GetOrders_InvalidCursor_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/orders?cursor=bad");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_CURSOR");
    }

    [Fact]
    public async Task GetOrder_NotFound_ReturnsNotFound()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync($"/api/v1/admin/orders/{Guid.NewGuid()}");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "ORDER_NOT_FOUND");
    }

    [Fact]
    public async Task GetAudit_InvalidAction_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/audit?action=bogus");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_AUDIT_ACTION");
    }

    [Fact]
    public async Task GetAudit_InvalidEntityType_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/audit?entityType=bogus");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_ENTITY_TYPE");
    }

    [Fact]
    public async Task GetAudit_InvalidDateRange_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/audit?from=2026-01-02T00:00:00Z&to=2026-01-01T00:00:00Z");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_DATE_RANGE");
    }

    [Fact]
    public async Task GetCancellationRules_InvalidCursor_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync("/api/v1/admin/cancellation-rules?cursor=bad");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_CURSOR");
    }

    [Fact]
    public async Task GetOrderEvents_InvalidCursor_ReturnsBadRequest()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var pickup = await TestData.SeedSiteAsync(db, hospital.Id, name: "Pickup", type: SiteType.Hospital);
        var dropoff = await TestData.SeedSiteAsync(db, null, name: "Dropoff", type: SiteType.Lab);
        var order = await TestData.SeedOrderAsync(db, hospital.Id, pickup.Id, dropoff.Id);
        using var client = _factory.CreateClient();
        AuthAdmin(client);
        var response = await client.GetAsync($"/api/v1/admin/orders/{order.Id}/events?cursor=bad");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "INVALID_CURSOR");
    }

    [Fact]
    public async Task ApproveRider_AlreadyApproved_ReturnsOk()
    {
        await using var db = DbAssert.CreateContext(_database);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsync($"/api/v1/admin/riders/{rider.Id}/approve", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ApproveRider_RejectedRider_ReturnsOk()
    {
        await using var db = DbAssert.CreateContext(_database);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, approvalStatus: RiderApprovalStatus.Rejected, isAvailable: false, rejectionReason: "No");
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsync($"/api/v1/admin/riders/{rider.Id}/approve", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RejectRider_ApprovedRider_ReturnsConflict()
    {
        await using var db = DbAssert.CreateContext(_database);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub);
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync($"/api/v1/admin/riders/{rider.Id}/reject", new { reason = "Late" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Conflict, "RIDER_APPROVAL_STATE_INVALID");
    }

    [Fact]
    public async Task RejectRider_AlreadyRejected_ReturnsOk()
    {
        await using var db = DbAssert.CreateContext(_database);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, approvalStatus: RiderApprovalStatus.Rejected, isAvailable: false, rejectionReason: "Old");
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync($"/api/v1/admin/riders/{rider.Id}/reject", new { reason = "Still no" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RejectRider_WhitespaceReason_ReturnsBadRequest()
    {
        await using var db = DbAssert.CreateContext(_database);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, approvalStatus: RiderApprovalStatus.Pending, isAvailable: false);
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync($"/api/v1/admin/riders/{rider.Id}/reject", new { reason = "   " });

        await ApiAssert.HasValidationErrorAsync(response, "Reason");
    }

    [Fact]
    public async Task RejectRider_ReasonTooLong_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var riderSub = Guid.NewGuid();
        var rider = await TestData.SeedRiderAsync(db, riderSub, approvalStatus: RiderApprovalStatus.Pending, isAvailable: false);
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync($"/api/v1/admin/riders/{rider.Id}/reject", new { reason = new string('x', 257) });

        await ApiAssert.HasValidationErrorAsync(response, "Reason");
    }

    [Fact]
    public async Task RejectRider_NotFound_ReturnsNotFound()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync($"/api/v1/admin/riders/{Guid.NewGuid()}/reject", new { reason = "No" });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "RIDER_NOT_FOUND");
    }

    [Fact]
    public async Task CreateCancellationRule_PastEffectiveTime_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync("/api/v1/admin/cancellation-rules", new
        {
            effectiveFrom = _factory.TimeProvider.GetUtcNow().AddHours(-1),
            cancellationFeePercentBeforePickup = 10,
            cancellationMinimumFeeNgn = 100,
            cancellationFeePercentAfterPickup = 20
        });

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.BadRequest, "CANCELLATION_RULE_EFFECTIVE_TIME_INVALID");
    }

    [Fact]
    public async Task CreateCancellationRule_DuplicateEffectiveTime_ReturnsConflict()
    {
        var effectiveFrom = _factory.TimeProvider.GetUtcNow().AddHours(2);
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var body = new
        {
            effectiveFrom,
            cancellationFeePercentBeforePickup = 10,
            cancellationMinimumFeeNgn = 100,
            cancellationFeePercentAfterPickup = 20
        };

        var first = await client.PostAsJsonAsync("/api/v1/admin/cancellation-rules", body);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync("/api/v1/admin/cancellation-rules", body);
        await ApiAssert.HasErrorAsync(second, HttpStatusCode.Conflict, "CANCELLATION_RULE_EFFECTIVE_TIME_EXISTS");
    }

    [Fact]
    public async Task CreateCancellationRule_PercentAbove100_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync("/api/v1/admin/cancellation-rules", new
        {
            effectiveFrom = _factory.TimeProvider.GetUtcNow().AddHours(2),
            cancellationFeePercentBeforePickup = 101,
            cancellationMinimumFeeNgn = 100,
            cancellationFeePercentAfterPickup = 20
        });

        await ApiAssert.HasValidationErrorAsync(response, "CancellationFeePercentBeforePickup");
    }

    [Fact]
    public async Task CreateCancellationRule_NegativeMinimumFee_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync("/api/v1/admin/cancellation-rules", new
        {
            effectiveFrom = _factory.TimeProvider.GetUtcNow().AddHours(2),
            cancellationFeePercentBeforePickup = 10,
            cancellationMinimumFeeNgn = -1,
            cancellationFeePercentAfterPickup = 20
        });

        await ApiAssert.HasValidationErrorAsync(response, "CancellationMinimumFeeNgn");
    }

    [Fact]
    public async Task CreateCancellationRule_MissingRequiredFields_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync("/api/v1/admin/cancellation-rules", new { });

        await ApiAssert.HasValidationErrorAsync(response, "EffectiveFrom");
    }

    [Fact]
    public async Task CreateCancellationRule_NotesTooLong_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.PostAsJsonAsync("/api/v1/admin/cancellation-rules", new
        {
            effectiveFrom = _factory.TimeProvider.GetUtcNow().AddHours(2),
            cancellationFeePercentBeforePickup = 10,
            cancellationMinimumFeeNgn = 100,
            cancellationFeePercentAfterPickup = 20,
            notes = new string('n', 257)
        });

        await ApiAssert.HasValidationErrorAsync(response, "Notes");
    }

    [Fact]
    public async Task GetActiveCancellationRule_None_ReturnsNotFound()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.GetAsync("/api/v1/admin/cancellation-rules/active");

        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "CANCELLATION_RULE_NOT_FOUND");
    }

    [Fact]
    public async Task ListRiders_LimitAboveMax_ReturnsValidationError()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.GetAsync("/api/v1/admin/riders?limit=101");

        await ApiAssert.HasValidationErrorAsync(response, "limit");
    }

    [Fact]
    public async Task ListRiders_UnknownHospitalFilter_ReturnsEmpty()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.GetAsync($"/api/v1/admin/riders?hospitalId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(0, json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task ListRiders_UnknownPhoneFilter_ReturnsEmpty()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.GetAsync("/api/v1/admin/riders?phone=00000000000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(0, json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task ListAudit_ValidCursorWithNoRows_ReturnsEmpty()
    {
        using var client = _factory.CreateClient();
        AuthAdmin(client);

        var response = await client.GetAsync("/api/v1/admin/audit?cursor=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
