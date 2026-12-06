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
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(3600, true)]
    [InlineData(3601, false)]
    public void IsValid_ValidatesInTransitDelaySeconds(int value, bool expected)
    {
        var settings = new DemoSimulationSettings { InTransitDelaySeconds = value };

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
}