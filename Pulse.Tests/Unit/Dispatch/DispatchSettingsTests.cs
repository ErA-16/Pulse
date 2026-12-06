using Pulse.Dispatch;

namespace Pulse.Tests.Unit.Dispatch;

public sealed class DispatchSettingsTests
{
    [Fact]
    public void IsValid_ReturnsTrue_ForDefaults()
    {
        Assert.True(DispatchSettings.IsValid(new DispatchSettings()));
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(3600, true)]
    [InlineData(3601, false)]
    public void IsValid_ValidatesOfferExpirySeconds(int value, bool expected)
    {
        var settings = new DispatchSettings { OfferExpirySeconds = value };

        Assert.Equal(expected, DispatchSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3600, true)]
    [InlineData(3601, false)]
    public void IsValid_ValidatesReofferDelaySeconds(int value, bool expected)
    {
        var settings = new DispatchSettings { ReofferDelaySeconds = value };

        Assert.Equal(expected, DispatchSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    public void IsValid_ValidatesPollIntervalSeconds(int value, bool expected)
    {
        var settings = new DispatchSettings { PollIntervalSeconds = value };

        Assert.Equal(expected, DispatchSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void IsValid_ValidatesBatchSize(int value, bool expected)
    {
        var settings = new DispatchSettings { BatchSize = value };

        Assert.Equal(expected, DispatchSettings.IsValid(settings));
    }
}