using Pulse.Orders;

namespace Pulse.Tests.Unit.Orders;

public sealed class OrderStatusParserTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void TryParse_ReturnsTrueAndNull_ForMissingValue(string? value)
    {
        var ok = OrderStatusParser.TryParse(value, out var status);

        Assert.True(ok);
        Assert.Null(status);
    }

    [Theory]
    [InlineData("Pending", OrderStatus.Pending)]
    [InlineData("pending", OrderStatus.Pending)]
    [InlineData("PENDING", OrderStatus.Pending)]
    [InlineData("Offered", OrderStatus.Offered)]
    [InlineData("Accepted", OrderStatus.Accepted)]
    [InlineData("PickedUp", OrderStatus.PickedUp)]
    [InlineData("pickedup", OrderStatus.PickedUp)]
    [InlineData("InTransit", OrderStatus.InTransit)]
    [InlineData("intransit", OrderStatus.InTransit)]
    [InlineData("Delivered", OrderStatus.Delivered)]
    [InlineData("DeliveryFailed", OrderStatus.DeliveryFailed)]
    [InlineData("deliveryfailed", OrderStatus.DeliveryFailed)]
    [InlineData("CancelRequested", OrderStatus.CancelRequested)]
    [InlineData("cancelrequested", OrderStatus.CancelRequested)]
    [InlineData("Cancelled", OrderStatus.Cancelled)]
    [InlineData("SlaBreached", OrderStatus.SlaBreached)]
    [InlineData("slabreached", OrderStatus.SlaBreached)]
    public void TryParse_ReturnsTrue_ForValidNames(string value, OrderStatus expected)
    {
        var ok = OrderStatusParser.TryParse(value, out var status);

        Assert.True(ok);
        Assert.Equal(expected, status);
    }

    [Theory]
    [InlineData("cancel_requested", OrderStatus.CancelRequested)]
    [InlineData("delivery_failed", OrderStatus.DeliveryFailed)]
    [InlineData("sla_breached", OrderStatus.SlaBreached)]
    [InlineData("picked_up", OrderStatus.PickedUp)]
    [InlineData("in_transit", OrderStatus.InTransit)]
    public void TryParse_AcceptsUnderscores(string value, OrderStatus expected)
    {
        var ok = OrderStatusParser.TryParse(value, out var status);

        Assert.True(ok);
        Assert.Equal(expected, status);
    }

    [Theory]
    [InlineData("cancel-requested")]
    [InlineData("delivery-failed")]
    [InlineData("not-a-status")]
    [InlineData("Pendingg")]
    [InlineData("999")]
    public void TryParse_ReturnsFalse_ForUnknownValues(string value)
    {
        var ok = OrderStatusParser.TryParse(value, out var status);

        Assert.False(ok);
        Assert.Null(status);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("5")]
    [InlineData("+5")]
    [InlineData("05")]
    [InlineData(" 5 ")]
    [InlineData("1")]
    public void TryParse_ReturnsFalse_ForNumericValues(string value)
    {
        var ok = OrderStatusParser.TryParse(value, out var status);

        Assert.False(ok);
        Assert.Null(status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Delivered")]
    [InlineData("DeliveryFailed")]
    [InlineData("Cancelled")]
    [InlineData("delivery_failed")]
    public void TryParseFinished_ReturnsTrue_ForFinishedOrMissing(string? value)
    {
        var ok = OrderStatusParser.TryParseFinished(value, out var status);

        Assert.True(ok);
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Offered")]
    [InlineData("Accepted")]
    [InlineData("PickedUp")]
    [InlineData("InTransit")]
    [InlineData("CancelRequested")]
    [InlineData("SlaBreached")]
    public void TryParseFinished_ReturnsFalse_ForNonFinishedStatuses(string value)
    {
        var ok = OrderStatusParser.TryParseFinished(value, out _);

        Assert.False(ok);
    }

    [Fact]
    public void TryParseFinished_ReturnsFalse_ForUnknownValue()
    {
        var ok = OrderStatusParser.TryParseFinished("nope", out var status);

        Assert.False(ok);
        Assert.Null(status);
    }
}