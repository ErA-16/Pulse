using Pulse.Notifications;

namespace Pulse.Tests.Unit.Notifications;

public sealed class EmailSettingsTests
{
    private static EmailSettings CreateValidEnabled() => new()
    {
        Enabled = true,
        Resend = new ResendSettings
        {
            ApiKey = "key",
            FromAddress = "no-reply@pulse.test",
            BaseUrl = "https://api.resend.com"
        },
        MaxAttempts = 5,
        RetryDelaySeconds = 60,
        BatchSize = 20,
        TimeoutSeconds = 10
    };

    [Fact]
    public void IsValid_ReturnsTrue_ForDefaults()
    {
        Assert.True(EmailSettings.IsValid(new EmailSettings()));
    }

    [Fact]
    public void IsValid_ReturnsTrue_ForValidEnabledSettings()
    {
        Assert.True(EmailSettings.IsValid(CreateValidEnabled()));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void IsValid_ValidatesMaxAttempts(int value, bool expected)
    {
        var settings = new EmailSettings
        {
            Enabled = true,
            Resend = new ResendSettings { ApiKey = "key", FromAddress = "no-reply@pulse.test", BaseUrl = "https://api.resend.com" },
            MaxAttempts = value,
            RetryDelaySeconds = 60,
            BatchSize = 20,
            TimeoutSeconds = 10
        };

        Assert.Equal(expected, EmailSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3600, true)]
    [InlineData(3601, false)]
    public void IsValid_ValidatesRetryDelaySeconds(int value, bool expected)
    {
        var settings = new EmailSettings
        {
            Enabled = true,
            Resend = new ResendSettings { ApiKey = "key", FromAddress = "no-reply@pulse.test", BaseUrl = "https://api.resend.com" },
            MaxAttempts = 5,
            RetryDelaySeconds = value,
            BatchSize = 20,
            TimeoutSeconds = 10
        };

        Assert.Equal(expected, EmailSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void IsValid_ValidatesBatchSize(int value, bool expected)
    {
        var settings = new EmailSettings
        {
            Enabled = true,
            Resend = new ResendSettings { ApiKey = "key", FromAddress = "no-reply@pulse.test", BaseUrl = "https://api.resend.com" },
            MaxAttempts = 5,
            RetryDelaySeconds = 60,
            BatchSize = value,
            TimeoutSeconds = 10
        };

        Assert.Equal(expected, EmailSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    public void IsValid_ValidatesTimeoutSeconds(int value, bool expected)
    {
        var settings = new EmailSettings
        {
            Enabled = true,
            Resend = new ResendSettings { ApiKey = "key", FromAddress = "no-reply@pulse.test", BaseUrl = "https://api.resend.com" },
            MaxAttempts = 5,
            RetryDelaySeconds = 60,
            BatchSize = 20,
            TimeoutSeconds = value
        };

        Assert.Equal(expected, EmailSettings.IsValid(settings));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-url")]
    [InlineData("ftp://api.resend.com")]
    [InlineData("/relative")]
    public void IsValid_ReturnsFalse_ForInvalidBaseUrl(string baseUrl)
    {
        var settings = new EmailSettings
        {
            Enabled = true,
            Resend = new ResendSettings { ApiKey = "key", FromAddress = "a@b.com", BaseUrl = baseUrl },
            MaxAttempts = 5,
            RetryDelaySeconds = 60,
            BatchSize = 20,
            TimeoutSeconds = 10
        };

        Assert.False(EmailSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsTrue_WhenDisabledWithoutCredentials()
    {
        var settings = new EmailSettings { Enabled = false };

        Assert.True(EmailSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenEnabledWithoutApiKey()
    {
        var settings = new EmailSettings
        {
            Enabled = true,
            Resend = new ResendSettings { ApiKey = null, FromAddress = "a@b.com", BaseUrl = "https://api.resend.com" },
            MaxAttempts = 5,
            RetryDelaySeconds = 60,
            BatchSize = 20,
            TimeoutSeconds = 10
        };

        Assert.False(EmailSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenEnabledWithoutFromAddress()
    {
        var settings = new EmailSettings
        {
            Enabled = true,
            Resend = new ResendSettings { ApiKey = "key", FromAddress = null, BaseUrl = "https://api.resend.com" },
            MaxAttempts = 5,
            RetryDelaySeconds = 60,
            BatchSize = 20,
            TimeoutSeconds = 10
        };

        Assert.False(EmailSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsTrue_WhenFromAddressIs320Characters()
    {
        var from = new string('a', 314) + "@b.com";
        var settings = new EmailSettings
        {
            Enabled = true,
            Resend = new ResendSettings { ApiKey = "key", FromAddress = from, BaseUrl = "https://api.resend.com" },
            MaxAttempts = 5,
            RetryDelaySeconds = 60,
            BatchSize = 20,
            TimeoutSeconds = 10
        };

        Assert.Equal(320, settings.Resend.FromAddress!.Length);
        Assert.True(EmailSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenFromAddressIs321Characters()
    {
        var from = new string('a', 315) + "@b.com";
        var settings = new EmailSettings
        {
            Enabled = true,
            Resend = new ResendSettings { ApiKey = "key", FromAddress = from, BaseUrl = "https://api.resend.com" },
            MaxAttempts = 5,
            RetryDelaySeconds = 60,
            BatchSize = 20,
            TimeoutSeconds = 10
        };

        Assert.Equal(321, settings.Resend.FromAddress!.Length);
        Assert.False(EmailSettings.IsValid(settings));
    }
}