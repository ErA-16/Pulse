using System.Net;
using System.Net.Http.Json;
using Pulse.Data;
using Pulse.Notifications;
using Pulse.Orders;
using Pulse.Tests.Support;

namespace Pulse.Tests.Integration.Notifications;

[Collection("Database")]
public sealed class NotificationAdversarialTests : IAsyncLifetime
{
    private readonly DatabaseFixture _database;
    private PulseWebAppFactory _factory = null!;

    public NotificationAdversarialTests(DatabaseFixture database) => _database = database;
    public async Task InitializeAsync() { await _database.ResetAsync(); _factory = new PulseWebAppFactory(); }
    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static void AuthHospital(HttpClient client, Guid hospitalId)
    {
        client.DefaultRequestHeaders.Add("X-Test-Authenticated", "true");
        client.DefaultRequestHeaders.Add("X-Test-Sub", Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add("X-Test-User", "hospital-user");
        client.DefaultRequestHeaders.Add("X-Test-Roles", "hospital");
        client.DefaultRequestHeaders.Add("X-Test-HospitalId", hospitalId.ToString());
    }

    private static void AuthRider(HttpClient client, Guid sub)
    {
        client.DefaultRequestHeaders.Add("X-Test-Authenticated", "true");
        client.DefaultRequestHeaders.Add("X-Test-Sub", sub.ToString());
        client.DefaultRequestHeaders.Add("X-Test-User", "rider-user");
        client.DefaultRequestHeaders.Add("X-Test-Roles", "rider");
    }

    [Fact]
    public async Task Get_PageZero_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        using var client = _factory.CreateClient();
        AuthHospital(client, hospital.Id);
        var response = await client.GetAsync("/api/v1/notifications?page=0");
        await ApiAssert.HasValidationErrorAsync(response, "page");
    }

    [Fact]
    public async Task Get_PageSizeAboveMax_ReturnsValidationError()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        using var client = _factory.CreateClient();
        AuthHospital(client, hospital.Id);
        var response = await client.GetAsync("/api/v1/notifications?pageSize=101");
        await ApiAssert.HasValidationErrorAsync(response, "pageSize");
    }

    [Fact]
    public async Task MarkRead_NotFound_ReturnsNotFound()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        using var client = _factory.CreateClient();
        AuthHospital(client, hospital.Id);
        var response = await client.PostAsync($"/api/v1/notifications/{Guid.NewGuid()}/read", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "NOTIFICATION_NOT_FOUND");
    }

    [Fact]
    public async Task MarkRead_OtherRecipient_ReturnsNotFound()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital1 = await TestData.SeedHospitalAsync(db, name: "H1");
        var hospital2 = await TestData.SeedHospitalAsync(db, name: "H2", email: "h2@test.local");
        var outbox = new OutboxMessage { Id = Guid.NewGuid(), EventName = "test.event", Payload = "{}", OccurredAt = DateTimeOffset.UtcNow };
        db.OutboxMessages.Add(outbox);
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            SourceOutboxMessageId = outbox.Id,
            RecipientType = NotificationRecipientType.Hospital,
            RecipientId = hospital1.Id,
            Title = "t",
            Body = "b",
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Notifications.Add(notification);
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        AuthHospital(client, hospital2.Id);
        var response = await client.PostAsync($"/api/v1/notifications/{notification.Id}/read", null);
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.NotFound, "NOTIFICATION_NOT_FOUND");
    }

    [Fact]
    public async Task Get_RiderNotRegistered_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        AuthRider(client, Guid.NewGuid());
        var response = await client.GetAsync("/api/v1/notifications");
        await ApiAssert.HasErrorAsync(response, HttpStatusCode.Forbidden, "FORBIDDEN");
    }

    [Fact]
    public async Task MarkAllRead_DoesNotTouchOtherRecipient()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital1 = await TestData.SeedHospitalAsync(db, name: "H1");
        var hospital2 = await TestData.SeedHospitalAsync(db, name: "H2", email: "h2@test.local");
        var outbox = new OutboxMessage { Id = Guid.NewGuid(), EventName = "test.event", Payload = "{}", OccurredAt = DateTimeOffset.UtcNow };
        db.OutboxMessages.Add(outbox);
        db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            SourceOutboxMessageId = outbox.Id,
            RecipientType = NotificationRecipientType.Hospital,
            RecipientId = hospital1.Id,
            Title = "t1",
            Body = "b1",
            CreatedAt = DateTimeOffset.UtcNow
        });
        db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            SourceOutboxMessageId = outbox.Id,
            RecipientType = NotificationRecipientType.Hospital,
            RecipientId = hospital2.Id,
            Title = "t2",
            Body = "b2",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        AuthHospital(client, hospital1.Id);
        var response = await client.PostAsync("/api/v1/notifications/read-all", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await using var check = DbAssert.CreateContext(_database);
        var other = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstAsync(check.Notifications.Where(n => n.RecipientId == hospital2.Id));
        Assert.Null(other.ReadAt);
    }

    [Fact]
    public async Task MarkRead_AlreadyRead_IsIdempotent()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var outbox = new OutboxMessage { Id = Guid.NewGuid(), EventName = "test.event", Payload = "{}", OccurredAt = DateTimeOffset.UtcNow };
        db.OutboxMessages.Add(outbox);
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            SourceOutboxMessageId = outbox.Id,
            RecipientType = NotificationRecipientType.Hospital,
            RecipientId = hospital.Id,
            Title = "t",
            Body = "b",
            CreatedAt = DateTimeOffset.UtcNow,
            ReadAt = DateTimeOffset.UtcNow.AddMinutes(-5)
        };
        db.Notifications.Add(notification);
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        AuthHospital(client, hospital.Id);
        var response = await client.PostAsync($"/api/v1/notifications/{notification.Id}/read", null);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Get_UnreadOnly_FiltersReadNotifications()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        var outbox1 = new OutboxMessage { Id = Guid.NewGuid(), EventName = "test.event.1", Payload = "{}", OccurredAt = DateTimeOffset.UtcNow };
        var outbox2 = new OutboxMessage { Id = Guid.NewGuid(), EventName = "test.event.2", Payload = "{}", OccurredAt = DateTimeOffset.UtcNow };
        db.OutboxMessages.AddRange(outbox1, outbox2);
        db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            SourceOutboxMessageId = outbox1.Id,
            RecipientType = NotificationRecipientType.Hospital,
            RecipientId = hospital.Id,
            Title = "read",
            Body = "b",
            CreatedAt = DateTimeOffset.UtcNow,
            ReadAt = DateTimeOffset.UtcNow
        });
        db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            SourceOutboxMessageId = outbox2.Id,
            RecipientType = NotificationRecipientType.Hospital,
            RecipientId = hospital.Id,
            Title = "unread",
            Body = "b",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        using var client = _factory.CreateClient();
        AuthHospital(client, hospital.Id);
        var response = await client.GetAsync("/api/v1/notifications?unreadOnly=true");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(1, json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Get_PageBeyondRange_ReturnsEmptyItems()
    {
        await using var db = DbAssert.CreateContext(_database);
        var hospital = await TestData.SeedHospitalAsync(db);
        using var client = _factory.CreateClient();
        AuthHospital(client, hospital.Id);

        var response = await client.GetAsync("/api/v1/notifications?page=999&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(0, json.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Get_HospitalWithoutClaim_ReturnsForbidden()
    {
        using var client = _factory.CreateClient();
        PulseWebAppFactory.Authenticate(client, "hospital", sub: Guid.NewGuid());
        var response = await client.GetAsync("/api/v1/notifications");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
