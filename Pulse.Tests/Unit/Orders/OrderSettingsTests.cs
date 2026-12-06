using Pulse.Orders;

namespace Pulse.Tests.Unit.Orders;

public sealed class OrderSettingsTests
{
    private static OrderSettings CreateValid() => new();

    [Fact]
    public void IsValid_ReturnsTrue_ForDefaults()
    {
        Assert.True(OrderSettings.IsValid(CreateValid()));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenBaseFeeIsNegative()
    {
        var settings = new OrderSettings { BaseFeeNgn = -1 };

        Assert.False(OrderSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenFeePerKmIsNegative()
    {
        var settings = new OrderSettings { FeePerKmNgn = -1 };

        Assert.False(OrderSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenMultiplierIsMissing()
    {
        var settings = new OrderSettings
        {
            Multipliers = new Dictionary<Priority, decimal>
            {
                [Priority.Urgent] = 1.5m,
                [Priority.Stat] = 2.0m
            }
        };

        Assert.False(OrderSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenMultiplierIsZero()
    {
        var settings = new OrderSettings
        {
            Multipliers = new Dictionary<Priority, decimal>
            {
                [Priority.Routine] = 0m,
                [Priority.Urgent] = 1.5m,
                [Priority.Stat] = 2.0m
            }
        };

        Assert.False(OrderSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenMultiplierIsNegative()
    {
        var settings = new OrderSettings
        {
            Multipliers = new Dictionary<Priority, decimal>
            {
                [Priority.Routine] = -1m,
                [Priority.Urgent] = 1.5m,
                [Priority.Stat] = 2.0m
            }
        };

        Assert.False(OrderSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenDeadlineIsMissing()
    {
        var settings = new OrderSettings
        {
            DeadlineMinutes = new Dictionary<Priority, int>
            {
                [Priority.Urgent] = 240,
                [Priority.Stat] = 90
            }
        };

        Assert.False(OrderSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenDeadlineIsZero()
    {
        var settings = new OrderSettings
        {
            DeadlineMinutes = new Dictionary<Priority, int>
            {
                [Priority.Routine] = 0,
                [Priority.Urgent] = 240,
                [Priority.Stat] = 90
            }
        };

        Assert.False(OrderSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenDeadlineExceeds2880()
    {
        var settings = new OrderSettings
        {
            DeadlineMinutes = new Dictionary<Priority, int>
            {
                [Priority.Routine] = 2881,
                [Priority.Urgent] = 240,
                [Priority.Stat] = 90
            }
        };

        Assert.False(OrderSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsTrue_WhenDeadlineIs2880()
    {
        var settings = new OrderSettings
        {
            DeadlineMinutes = new Dictionary<Priority, int>
            {
                [Priority.Routine] = 2880,
                [Priority.Urgent] = 240,
                [Priority.Stat] = 90
            }
        };

        Assert.True(OrderSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(-50.01, 8)]
    [InlineData(2, 50.01)]
    [InlineData(8, 2)]
    public void IsValid_ReturnsFalse_WhenTemperatureRangeIsInvalid(decimal min, decimal max)
    {
        var settings = new OrderSettings
        {
            TemperatureMinC = min,
            TemperatureMaxC = max
        };

        Assert.False(OrderSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsTrue_WhenTemperatureRangeAtBounds()
    {
        var settings = new OrderSettings
        {
            TemperatureMinC = -50,
            TemperatureMaxC = 50
        };

        Assert.True(OrderSettings.IsValid(settings));
    }
}