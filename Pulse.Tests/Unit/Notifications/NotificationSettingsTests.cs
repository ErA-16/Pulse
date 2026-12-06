using Pulse.Notifications;

namespace Pulse.Tests.Unit.Notifications;

public sealed class NotificationSettingsTests
{
    [Fact]
    public void IsValid_ReturnsTrue_ForDefaults()
    {
        Assert.True(NotificationSettings.IsValid(new NotificationSettings()));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    public void IsValid_ValidatesPollIntervalSeconds(int value, bool expected)
    {
        var settings = new NotificationSettings { PollIntervalSeconds = value };

        Assert.Equal(expected, NotificationSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void IsValid_ValidatesBatchSize(int value, bool expected)
    {
        var settings = new NotificationSettings { BatchSize = value };

        Assert.Equal(expected, NotificationSettings.IsValid(settings));
    }
}