using Pulse.Dispatch;
using Pulse.Orders;

namespace Pulse.Tests.Unit.Orders;

public sealed class OrderResponseTests
{
    private static Order CreateOrder()
    {
        return new Order
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            HospitalId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            PickupSiteId = Guid.Parse("33333333-3333-3333-3333-333333333333"),
            PickupSite = new Site
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                HospitalId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Name = "Pickup",
                Type = SiteType.Hospital,
                Address = "1 Pickup St",
                Latitude = 6.5,
                Longitude = 3.3
            },
            DropoffSiteId = Guid.Parse("44444444-4444-4444-4444-444444444444"),
            DropoffSite = new Site
            {
                Id = Guid.Parse("44444444-4444-4444-4444-444444444444"),
                HospitalId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Name = "Dropoff",
                Type = SiteType.Lab,
                Address = "2 Dropoff St",
                Latitude = 6.6,
                Longitude = 3.4
            },
            Priority = Priority.Urgent,
            SampleType = SampleType.Blood,
            Status = OrderStatus.Accepted,
            Price = 1234.56m,
            DeadlineAt = new DateTimeOffset(2026, 11, 20, 14, 0, 0, TimeSpan.Zero),
            AcceptedAt = new DateTimeOffset(2026, 11, 20, 12, 30, 0, TimeSpan.Zero),
            PickedUpAt = null,
            InTransitAt = null,
            CompletedAt = null,
            AssignedRiderId = Guid.Parse("55555555-5555-5555-5555-555555555555"),
            LastDispatchAttemptAt = null,
            IdempotencyKey = "key",
            Version = 7,
            CreatedAt = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero),
            UpdatedAt = new DateTimeOffset(2026, 11, 20, 12, 30, 0, TimeSpan.Zero)
        };
    }

    [Fact]
    public void From_MapsAllFields()
    {
        var order = CreateOrder();

        var response = OrderResponse.From(order);

        Assert.Equal(order.Id, response.Id);
        Assert.Equal(order.Status, response.Status);
        Assert.Equal(order.Priority, response.Priority);
        Assert.Equal(order.SampleType, response.SampleType);
        Assert.Equal(order.Price, response.Price);
        Assert.Equal(order.DeadlineAt, response.DeadlineAt);
        Assert.Equal(order.AcceptedAt, response.AcceptedAt);
        Assert.Equal(order.PickedUpAt, response.PickedUpAt);
        Assert.Equal(order.InTransitAt, response.InTransitAt);
        Assert.Equal(order.CompletedAt, response.CompletedAt);
        Assert.Equal(order.AssignedRiderId, response.AssignedRiderId);
        Assert.Equal(order.Version, response.Version);
        Assert.Equal(order.CreatedAt, response.CreatedAt);
        Assert.Equal(order.UpdatedAt, response.UpdatedAt);
        Assert.Null(response.RiderPhoneNumber);
        Assert.Null(response.RiderDisplayName);

        Assert.Equal(order.PickupSite.Id, response.PickupSite.Id);
        Assert.Equal(order.PickupSite.Name, response.PickupSite.Name);
        Assert.Equal(order.PickupSite.Type, response.PickupSite.Type);
        Assert.Equal(order.PickupSite.Address, response.PickupSite.Address);
        Assert.Equal(order.PickupSite.Latitude, response.PickupSite.Latitude);
        Assert.Equal(order.PickupSite.Longitude, response.PickupSite.Longitude);

        Assert.Equal(order.DropoffSite.Id, response.DropoffSite.Id);
        Assert.Equal(order.DropoffSite.Name, response.DropoffSite.Name);
        Assert.Equal(order.DropoffSite.Type, response.DropoffSite.Type);
        Assert.Equal(order.DropoffSite.Address, response.DropoffSite.Address);
        Assert.Equal(order.DropoffSite.Latitude, response.DropoffSite.Latitude);
        Assert.Equal(order.DropoffSite.Longitude, response.DropoffSite.Longitude);
    }

    [Fact]
    public void Projection_MapsAllFields()
    {
        var order = CreateOrder();
        var compiled = OrderResponse.Projection.Compile();

        var response = compiled(order);

        Assert.Equal(order.Id, response.Id);
        Assert.Equal(order.Status, response.Status);
        Assert.Equal(order.Priority, response.Priority);
        Assert.Equal(order.SampleType, response.SampleType);
        Assert.Equal(order.Price, response.Price);
        Assert.Equal(order.DeadlineAt, response.DeadlineAt);
        Assert.Equal(order.AcceptedAt, response.AcceptedAt);
        Assert.Equal(order.AssignedRiderId, response.AssignedRiderId);
        Assert.Equal(order.Version, response.Version);
        Assert.Equal(order.PickupSite.Name, response.PickupSite.Name);
        Assert.Equal(order.DropoffSite.Name, response.DropoffSite.Name);
        Assert.Null(response.RiderPhoneNumber);
        Assert.Null(response.RiderDisplayName);
    }

    [Fact]
    public void From_KeepsNullOptionalFields()
    {
        var order = CreateOrder();
        order.AcceptedAt = null;
        order.CompletedAt = null;
        order.AssignedRiderId = null;

        var response = OrderResponse.From(order);

        Assert.Null(response.AcceptedAt);
        Assert.Null(response.CompletedAt);
        Assert.Null(response.AssignedRiderId);
        Assert.Null(response.RiderPhoneNumber);
        Assert.Null(response.RiderDisplayName);
    }

    [Fact]
    public void From_MapsSampleFields()
    {
        var order = CreateOrder();
        var flaggedAt = new DateTimeOffset(2026, 11, 20, 12, 50, 0, TimeSpan.Zero);
        var decidedAt = new DateTimeOffset(2026, 11, 20, 13, 0, 0, TimeSpan.Zero);
        order.LatestTemperatureC = 12.5m;
        order.IsFlagged = true;
        order.FlaggedAt = flaggedAt;
        order.SampleDecision = SampleDecision.Rejected;
        order.SampleDecisionAt = decidedAt;
        order.SampleDecisionReason = "Broken cold chain";

        var response = OrderResponse.From(order);

        Assert.Equal(12.5m, response.LatestTemperatureC);
        Assert.True(response.IsFlagged);
        Assert.Equal(flaggedAt, response.FlaggedAt);
        Assert.Equal(SampleDecision.Rejected, response.SampleDecision);
        Assert.Equal(decidedAt, response.SampleDecisionAt);
        Assert.Equal("Broken cold chain", response.SampleDecisionReason);
    }

    [Fact]
    public void Projection_MapsSampleFields()
    {
        var order = CreateOrder();
        var flaggedAt = new DateTimeOffset(2026, 11, 20, 12, 50, 0, TimeSpan.Zero);
        var decidedAt = new DateTimeOffset(2026, 11, 20, 13, 0, 0, TimeSpan.Zero);
        order.LatestTemperatureC = 1.5m;
        order.IsFlagged = true;
        order.FlaggedAt = flaggedAt;
        order.SampleDecision = SampleDecision.Accepted;
        order.SampleDecisionAt = decidedAt;
        order.SampleDecisionReason = null;

        var response = OrderResponse.Projection.Compile()(order);

        Assert.Equal(1.5m, response.LatestTemperatureC);
        Assert.True(response.IsFlagged);
        Assert.Equal(flaggedAt, response.FlaggedAt);
        Assert.Equal(SampleDecision.Accepted, response.SampleDecision);
        Assert.Equal(decidedAt, response.SampleDecisionAt);
        Assert.Null(response.SampleDecisionReason);
    }

    [Theory]
    [InlineData(OrderStatus.PickedUp, true)]
    [InlineData(OrderStatus.InTransit, true)]
    [InlineData(OrderStatus.SlaBreached, true)]
    [InlineData(OrderStatus.CancelRequested, true)]
    [InlineData(OrderStatus.DeliveryFailed, true)]
    [InlineData(OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.Cancelled, false)]
    [InlineData(OrderStatus.Accepted, false)]
    public void From_RiderPhoneNumber_FollowsVisibilityRule(OrderStatus status, bool visible)
    {
        var order = CreateOrder();
        order.Status = status;
        order.PickedUpAt = new DateTimeOffset(2026, 11, 20, 12, 45, 0, TimeSpan.Zero);
        order.AssignedRider = new Rider
        {
            Id = order.AssignedRiderId!.Value,
            DisplayName = "Tunde Adebayo",
            PhoneNumber = "+2348000000001"
        };

        var response = OrderResponse.From(order);

        Assert.Equal(visible ? "+2348000000001" : null, response.RiderPhoneNumber);
        Assert.Equal("Tunde Adebayo", response.RiderDisplayName);
    }
}