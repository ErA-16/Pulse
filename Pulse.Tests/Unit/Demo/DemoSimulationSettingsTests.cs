using Pulse.Demo;

namespace Pulse.Tests.Unit.Demo;

public sealed class DemoSimulationSettingsTests
{
    [Fact]
    public void IsValid_ReturnsTrue_ForDefaults()
    {
        Assert.True(DemoSimulationSettings.IsValid(new DemoSimulationSettings()));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    public void IsValid_ValidatesPollIntervalSeconds(int value, bool expected)
    {
        var settings = new DemoSimulationSettings { PollIntervalSeconds = value };

        Assert.Equal(expected, DemoSimulationSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void IsValid_ValidatesBatchSize(int value, bool expected)
    {
        var settings = new DemoSimulationSettings { BatchSize = value };

        Assert.Equal(expected, DemoSimulationSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void IsValid_ValidatesAcceptDelaySeconds(int value, bool expected)
    {
        var settings = new DemoSimulationSettings { AcceptDelaySeconds = value };

        Assert.Equal(expected, DemoSimulationSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(3600, true)]
    [InlineData(3601, false)]
    public void IsValid_ValidatesPickupDelaySeconds(int value, bool expected)
    {
        var settings = new DemoSimulationSettings { PickupDelaySeconds = value };

        Assert.Equal(expected, DemoSimulationSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3600, true)]
    [InlineData(3601, false)]
    public void IsValid_ValidatesDeliveredDelaySeconds(int value, bool expected)
    {
        var settings = new DemoSimulationSettings { DeliveredDelaySeconds = value };

        Assert.Equal(expected, DemoSimulationSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    public void IsValid_ValidatesLocationUpdateSeconds(int value, bool expected)
    {
        var settings = new DemoSimulationSettings { LocationUpdateSeconds = value };

        Assert.Equal(expected, DemoSimulationSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenScenarioPercentagesDoNotTotal100()
    {
        var settings = new DemoSimulationSettings { NormalScenarioPercent = 60 };

        Assert.False(DemoSimulationSettings.IsValid(settings));
    }

    [Fact]
    public void GetScenario_IsStableForSameOrderId()
    {
        var settings = new DemoSimulationSettings();
        var orderId = Guid.Parse("00000000-0000-0000-0000-000000000010");

        var first = DemoSimulationSettings.GetScenario(orderId, settings);
        var second = DemoSimulationSettings.GetScenario(orderId, settings);

        Assert.Equal(first, second);
    }

    [Fact]
    public void GetScenario_UsesConfiguredRanges()
    {
        var settings = new DemoSimulationSettings
        {
            NormalScenarioPercent = 0,
            LateScenarioPercent = 0,
            OfflineScenarioPercent = 0,
            LowTemperatureScenarioPercent = 0,
            HighTemperatureScenarioPercent = 0,
            CombinationScenarioPercent = 100
        };

        var scenario = DemoSimulationSettings.GetScenario(Guid.NewGuid(), settings);

        Assert.Equal(DemoScenario.DelayedLowTemperature, scenario);
    }

    [Fact]
    public void GetActiveFault_ReturnsNull_BeforeFaultWindow()
    {
        var settings = new DemoSimulationSettings();
        var inTransitAt = DateTimeOffset.Parse("2026-12-21T10:00:00Z");

        var fault = DemoSimulationSettings.GetActiveFault(
            DemoScenario.Offline,
            Pulse.Orders.OrderStatus.InTransit,
            pickedUpAt: inTransitAt.AddMinutes(-1),
            inTransitAt: inTransitAt,
            completedAt: null,
            utcNow: inTransitAt.AddSeconds(1),
            settings);

        Assert.Null(fault);
    }

    [Fact]
    public void GetActiveFault_ReturnsLabel_WhenOfflineWindowStarts()
    {
        var settings = new DemoSimulationSettings();
        var inTransitAt = DateTimeOffset.Parse("2026-12-21T10:00:00Z");

        var fault = DemoSimulationSettings.GetActiveFault(
            DemoScenario.Offline,
            Pulse.Orders.OrderStatus.InTransit,
            pickedUpAt: inTransitAt.AddMinutes(-1),
            inTransitAt: inTransitAt,
            completedAt: null,
            utcNow: inTransitAt.AddSeconds(settings.OfflineAfterInTransitSeconds),
            settings);

        Assert.Equal("Simulated: rider offline", fault);
    }
}
