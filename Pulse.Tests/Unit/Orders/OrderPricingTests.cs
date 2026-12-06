using Pulse.Orders;

namespace Pulse.Tests.Unit.Orders;

public sealed class OrderPricingTests
{
    private static OrderSettings CreateSettings() => new()
    {
        BaseFeeNgn = 2000,
        FeePerKmNgn = 250,
        Multipliers = new Dictionary<Priority, decimal>
        {
            [Priority.Routine] = 1.0m,
            [Priority.Urgent] = 1.5m,
            [Priority.Stat] = 2.0m
        },
        DeadlineMinutes = new Dictionary<Priority, int>
        {
            [Priority.Routine] = 1440,
            [Priority.Urgent] = 240,
            [Priority.Stat] = 90
        }
    };

    [Fact]
    public void DistanceKm_ReturnsZero_ForSamePoint()
    {
        var distance = OrderPricing.DistanceKm(6.5244, 3.3792, 6.5244, 3.3792);

        Assert.Equal(0, distance, 6);
    }

    [Fact]
    public void DistanceKm_ReturnsAbout111Km_ForOneDegreeLatitude()
    {
        var distance = OrderPricing.DistanceKm(0, 0, 1, 0);

        Assert.InRange(distance, 110.5, 111.8);
    }

    [Fact]
    public void DistanceKm_ReturnsAbout111Km_ForOneDegreeLongitudeAtEquator()
    {
        var distance = OrderPricing.DistanceKm(0, 0, 0, 1);

        Assert.InRange(distance, 110.5, 111.8);
    }

    [Fact]
    public void DistanceKm_ReturnsAbout56Km_ForOneDegreeLongitudeAt60Degrees()
    {
        var distance = OrderPricing.DistanceKm(60, 0, 60, 1);

        Assert.InRange(distance, 55.0, 56.2);
    }

    [Fact]
    public void DistanceKm_HandlesAntimeridianCrossing()
    {
        var distance = OrderPricing.DistanceKm(0, 179.9, 0, -179.9);

        Assert.InRange(distance, 21.5, 23.0);
    }

    [Fact]
    public void DistanceKm_ReturnsAbout20015Km_ForPoleToPole()
    {
        var distance = OrderPricing.DistanceKm(90, 0, -90, 0);

        Assert.InRange(distance, 20000, 20040);
    }

    [Fact]
    public void PriceFor_UsesBaseFeeDistanceAndMultiplier()
    {
        var settings = CreateSettings();

        var price = OrderPricing.PriceFor(10, Priority.Urgent, settings);

        Assert.Equal(6750m, price);
    }

    [Theory]
    [InlineData(Priority.Routine, 2000)]
    [InlineData(Priority.Urgent, 3000)]
    [InlineData(Priority.Stat, 4000)]
    public void PriceFor_UsesBaseFeeAndMultiplier_AtZeroDistance(Priority priority, decimal expected)
    {
        var settings = CreateSettings();

        var price = OrderPricing.PriceFor(0, priority, settings);

        Assert.Equal(expected, price);
    }

    [Fact]
    public void PriceFor_RoundsHalfCentAwayFromZero()
    {
        var settings = new OrderSettings
        {
            BaseFeeNgn = 0,
            FeePerKmNgn = 1,
            Multipliers = new Dictionary<Priority, decimal> { [Priority.Routine] = 1.0m },
            DeadlineMinutes = new Dictionary<Priority, int> { [Priority.Routine] = 60 }
        };

        var price = OrderPricing.PriceFor(0.005, Priority.Routine, settings);

        Assert.Equal(0.01m, price);
    }

    [Fact]
    public void PriceFor_Throws_WhenMultiplierIsMissing()
    {
        var settings = new OrderSettings
        {
            BaseFeeNgn = 2000,
            FeePerKmNgn = 250,
            Multipliers = new Dictionary<Priority, decimal>(),
            DeadlineMinutes = new Dictionary<Priority, int> { [Priority.Routine] = 60 }
        };

        Assert.Throws<InvalidOperationException>(() => OrderPricing.PriceFor(1, Priority.Routine, settings));
    }

    [Theory]
    [InlineData(Priority.Stat, 90)]
    [InlineData(Priority.Urgent, 240)]
    [InlineData(Priority.Routine, 1440)]
    public void DeadlineFor_UsesConfiguredMinutes(Priority priority, int minutes)
    {
        var settings = CreateSettings();
        var now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

        var deadline = OrderPricing.DeadlineFor(priority, now, settings);

        Assert.Equal(now.AddMinutes(minutes), deadline);
    }

    [Fact]
    public void DeadlineFor_AllowsExactlyTwoDays()
    {
        var settings = new OrderSettings
        {
            BaseFeeNgn = 0,
            FeePerKmNgn = 0,
            Multipliers = new Dictionary<Priority, decimal> { [Priority.Routine] = 1.0m },
            DeadlineMinutes = new Dictionary<Priority, int> { [Priority.Routine] = 2880 }
        };
        var now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

        var deadline = OrderPricing.DeadlineFor(Priority.Routine, now, settings);

        Assert.Equal(now.AddDays(2), deadline);
    }

    [Fact]
    public void DeadlineFor_Throws_WhenDeadlineExceedsTwoDays()
    {
        var settings = new OrderSettings
        {
            BaseFeeNgn = 0,
            FeePerKmNgn = 0,
            Multipliers = new Dictionary<Priority, decimal> { [Priority.Routine] = 1.0m },
            DeadlineMinutes = new Dictionary<Priority, int> { [Priority.Routine] = 2881 }
        };
        var now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

        Assert.Throws<InvalidOperationException>(() => OrderPricing.DeadlineFor(Priority.Routine, now, settings));
    }

    [Fact]
    public void DeadlineFor_Throws_WhenDeadlineIsMissing()
    {
        var settings = new OrderSettings
        {
            BaseFeeNgn = 0,
            FeePerKmNgn = 0,
            Multipliers = new Dictionary<Priority, decimal> { [Priority.Routine] = 1.0m },
            DeadlineMinutes = new Dictionary<Priority, int>()
        };
        var now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

        Assert.Throws<InvalidOperationException>(() => OrderPricing.DeadlineFor(Priority.Routine, now, settings));
    }

    [Fact]
    public void CancellationFeeBeforePickup_UsesPercentWhenHigherThanMinimum()
    {
        var rule = new CancellationRule
        {
            CancellationFeePercentBeforePickup = 10m,
            CancellationMinimumFeeNgn = 100m
        };

        var fee = OrderPricing.CancellationFeeBeforePickup(5000m, rule);

        Assert.Equal(500m, fee);
    }

    [Fact]
    public void CancellationFeeBeforePickup_UsesMinimumWhenHigherThanPercent()
    {
        var rule = new CancellationRule
        {
            CancellationFeePercentBeforePickup = 10m,
            CancellationMinimumFeeNgn = 1000m
        };

        var fee = OrderPricing.CancellationFeeBeforePickup(5000m, rule);

        Assert.Equal(1000m, fee);
    }

    [Fact]
    public void CancellationFeeBeforePickup_RoundsAwayFromZero()
    {
        var rule = new CancellationRule
        {
            CancellationFeePercentBeforePickup = 1m,
            CancellationMinimumFeeNgn = 0m
        };

        var fee = OrderPricing.CancellationFeeBeforePickup(1000.5m, rule);

        Assert.Equal(10.01m, fee);
    }

    [Fact]
    public void CancellationFeeBeforePickup_DoesNotExceedOrderPrice()
    {
        var rule = new CancellationRule
        {
            CancellationFeePercentBeforePickup = 10m,
            CancellationMinimumFeeNgn = 5000m
        };

        var fee = OrderPricing.CancellationFeeBeforePickup(1000m, rule);

        Assert.True(fee <= 1000m, $"Expected fee <= 1000 but got {fee}");
    }

    [Fact]
    public void CancellationFeeAfterPickup_UsesPercentPlusReturnCost()
    {
        var rule = new CancellationRule
        {
            CancellationFeePercentAfterPickup = 20m
        };
        var settings = new OrderSettings
        {
            BaseFeeNgn = 0,
            FeePerKmNgn = 250,
            Multipliers = new Dictionary<Priority, decimal> { [Priority.Routine] = 1.0m },
            DeadlineMinutes = new Dictionary<Priority, int> { [Priority.Routine] = 60 }
        };

        var fee = OrderPricing.CancellationFeeAfterPickup(5000m, 4, rule, settings);

        Assert.Equal(2000m, fee);
    }

    [Fact]
    public void CancellationFeeAfterPickup_IsCappedAtOrderPrice()
    {
        var rule = new CancellationRule
        {
            CancellationFeePercentAfterPickup = 80m
        };
        var settings = new OrderSettings
        {
            BaseFeeNgn = 0,
            FeePerKmNgn = 250,
            Multipliers = new Dictionary<Priority, decimal> { [Priority.Routine] = 1.0m },
            DeadlineMinutes = new Dictionary<Priority, int> { [Priority.Routine] = 60 }
        };

        var fee = OrderPricing.CancellationFeeAfterPickup(5000m, 20, rule, settings);

        Assert.Equal(5000m, fee);
    }

    [Fact]
    public void CancellationFeeAfterPickup_RoundsAwayFromZero()
    {
        var rule = new CancellationRule
        {
            CancellationFeePercentAfterPickup = 1m
        };
        var settings = new OrderSettings
        {
            BaseFeeNgn = 0,
            FeePerKmNgn = 1,
            Multipliers = new Dictionary<Priority, decimal> { [Priority.Routine] = 1.0m },
            DeadlineMinutes = new Dictionary<Priority, int> { [Priority.Routine] = 60 }
        };

        var fee = OrderPricing.CancellationFeeAfterPickup(1000.5m, 0.005, rule, settings);

        Assert.Equal(10.01m, fee);
    }
}
