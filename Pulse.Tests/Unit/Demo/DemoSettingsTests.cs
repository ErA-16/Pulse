using Pulse.Demo;

namespace Pulse.Tests.Unit.Demo;

public sealed class DemoSettingsTests
{
    [Fact]
    public void IsValid_ReturnsTrue_ForDefaults()
    {
        Assert.True(DemoSettings.IsValid(new DemoSettings()));
    }

    [Fact]
    public void IsValid_ReturnsTrue_WhenEnabledButNotSeeding()
    {
        var settings = new DemoSettings { Enabled = true, SeedRiders = false };

        Assert.True(DemoSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenSeedingWithNoRiders()
    {
        var settings = new DemoSettings { Enabled = true, SeedRiders = true, Riders = [] };

        Assert.False(DemoSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenRiderMissingEmail()
    {
        var settings = new DemoSettings
        {
            Enabled = true,
            SeedRiders = true,
            Riders = [new DemoRiderSettings { Email = "", PhoneNumber = "1234567" }]
        };

        Assert.False(DemoSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenRiderMissingPhoneNumber()
    {
        var settings = new DemoSettings
        {
            Enabled = true,
            SeedRiders = true,
            Riders = [new DemoRiderSettings { Email = "rider@pulse.local", PhoneNumber = "" }]
        };

        Assert.False(DemoSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsTrue_WhenSeedingWithValidRiders()
    {
        var settings = new DemoSettings
        {
            Enabled = true,
            SeedRiders = true,
            Riders = [new DemoRiderSettings { Email = "rider@pulse.local", PhoneNumber = "1234567" }]
        };

        Assert.True(DemoSettings.IsValid(settings));
    }
}