using KafkaSaslMechanism = Confluent.Kafka.SaslMechanism;
using KafkaSecurityProtocol = Confluent.Kafka.SecurityProtocol;
using Pulse.Kafka;

namespace Pulse.Tests.Unit.Kafka;

public sealed class KafkaSettingsTests
{
    private static KafkaSettings CreateValidEnabled() => new()
    {
        Enabled = true,
        BootstrapServers = "localhost:9092",
        Topic = "pulse.order-events",
        ClientId = "pulse-api",
        SecurityProtocol = KafkaSecurityProtocol.SaslSsl,
        SaslMechanism = KafkaSaslMechanism.ScramSha256,
        SaslUsername = "user",
        SaslPassword = "pass",
        SslCaLocation = "/path/ca.pem",
        PollIntervalSeconds = 2,
        BatchSize = 50,
        MessageTimeoutMs = 10000
    };

    [Fact]
    public void IsValid_ReturnsTrue_ForDefaults()
    {
        Assert.True(KafkaSettings.IsValid(new KafkaSettings()));
    }

    [Fact]
    public void IsValid_ReturnsTrue_ForValidEnabledSettings()
    {
        Assert.True(KafkaSettings.IsValid(CreateValidEnabled()));
    }

    [Fact]
    public void IsValid_ReturnsTrue_WhenDisabledWithEmptyBootstrap()
    {
        var settings = new KafkaSettings { Enabled = false, BootstrapServers = "" };

        Assert.True(KafkaSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(60, true)]
    [InlineData(61, false)]
    public void IsValid_ValidatesPollIntervalSeconds(int value, bool expected)
    {
        var baseSettings = CreateValidEnabled();
        var settings = new KafkaSettings
        {
            Enabled = baseSettings.Enabled,
            BootstrapServers = baseSettings.BootstrapServers,
            Topic = baseSettings.Topic,
            ClientId = baseSettings.ClientId,
            SecurityProtocol = baseSettings.SecurityProtocol,
            SaslMechanism = baseSettings.SaslMechanism,
            SaslUsername = baseSettings.SaslUsername,
            SaslPassword = baseSettings.SaslPassword,
            SslCaLocation = baseSettings.SslCaLocation,
            PollIntervalSeconds = value,
            BatchSize = baseSettings.BatchSize,
            MessageTimeoutMs = baseSettings.MessageTimeoutMs
        };

        Assert.Equal(expected, KafkaSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void IsValid_ValidatesBatchSize(int value, bool expected)
    {
        var baseSettings = CreateValidEnabled();
        var settings = new KafkaSettings
        {
            Enabled = baseSettings.Enabled,
            BootstrapServers = baseSettings.BootstrapServers,
            Topic = baseSettings.Topic,
            ClientId = baseSettings.ClientId,
            SecurityProtocol = baseSettings.SecurityProtocol,
            SaslMechanism = baseSettings.SaslMechanism,
            SaslUsername = baseSettings.SaslUsername,
            SaslPassword = baseSettings.SaslPassword,
            SslCaLocation = baseSettings.SslCaLocation,
            PollIntervalSeconds = baseSettings.PollIntervalSeconds,
            BatchSize = value,
            MessageTimeoutMs = baseSettings.MessageTimeoutMs
        };

        Assert.Equal(expected, KafkaSettings.IsValid(settings));
    }

    [Theory]
    [InlineData(999, false)]
    [InlineData(1000, true)]
    [InlineData(60000, true)]
    [InlineData(60001, false)]
    public void IsValid_ValidatesMessageTimeoutMs(int value, bool expected)
    {
        var baseSettings = CreateValidEnabled();
        var settings = new KafkaSettings
        {
            Enabled = baseSettings.Enabled,
            BootstrapServers = baseSettings.BootstrapServers,
            Topic = baseSettings.Topic,
            ClientId = baseSettings.ClientId,
            SecurityProtocol = baseSettings.SecurityProtocol,
            SaslMechanism = baseSettings.SaslMechanism,
            SaslUsername = baseSettings.SaslUsername,
            SaslPassword = baseSettings.SaslPassword,
            SslCaLocation = baseSettings.SslCaLocation,
            PollIntervalSeconds = baseSettings.PollIntervalSeconds,
            BatchSize = baseSettings.BatchSize,
            MessageTimeoutMs = value
        };

        Assert.Equal(expected, KafkaSettings.IsValid(settings));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenEnabledWithoutBootstrapServers()
    {
        var s = CreateValidEnabled();
        Assert.False(KafkaSettings.IsValid(new KafkaSettings { Enabled = true, BootstrapServers = "", Topic = s.Topic, ClientId = s.ClientId, SecurityProtocol = s.SecurityProtocol, SaslMechanism = s.SaslMechanism, SaslUsername = s.SaslUsername, SaslPassword = s.SaslPassword, SslCaLocation = s.SslCaLocation, PollIntervalSeconds = s.PollIntervalSeconds, BatchSize = s.BatchSize, MessageTimeoutMs = s.MessageTimeoutMs }));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenEnabledWithoutTopic()
    {
        var s = CreateValidEnabled();
        Assert.False(KafkaSettings.IsValid(new KafkaSettings { Enabled = true, BootstrapServers = s.BootstrapServers, Topic = "", ClientId = s.ClientId, SecurityProtocol = s.SecurityProtocol, SaslMechanism = s.SaslMechanism, SaslUsername = s.SaslUsername, SaslPassword = s.SaslPassword, SslCaLocation = s.SslCaLocation, PollIntervalSeconds = s.PollIntervalSeconds, BatchSize = s.BatchSize, MessageTimeoutMs = s.MessageTimeoutMs }));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenEnabledWithoutClientId()
    {
        var s = CreateValidEnabled();
        Assert.False(KafkaSettings.IsValid(new KafkaSettings { Enabled = true, BootstrapServers = s.BootstrapServers, Topic = s.Topic, ClientId = "", SecurityProtocol = s.SecurityProtocol, SaslMechanism = s.SaslMechanism, SaslUsername = s.SaslUsername, SaslPassword = s.SaslPassword, SslCaLocation = s.SslCaLocation, PollIntervalSeconds = s.PollIntervalSeconds, BatchSize = s.BatchSize, MessageTimeoutMs = s.MessageTimeoutMs }));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenEnabledWithoutSaslUsername()
    {
        var s = CreateValidEnabled();
        Assert.False(KafkaSettings.IsValid(new KafkaSettings { Enabled = true, BootstrapServers = s.BootstrapServers, Topic = s.Topic, ClientId = s.ClientId, SecurityProtocol = s.SecurityProtocol, SaslMechanism = s.SaslMechanism, SaslUsername = null, SaslPassword = s.SaslPassword, SslCaLocation = s.SslCaLocation, PollIntervalSeconds = s.PollIntervalSeconds, BatchSize = s.BatchSize, MessageTimeoutMs = s.MessageTimeoutMs }));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenEnabledWithoutSaslPassword()
    {
        var s = CreateValidEnabled();
        Assert.False(KafkaSettings.IsValid(new KafkaSettings { Enabled = true, BootstrapServers = s.BootstrapServers, Topic = s.Topic, ClientId = s.ClientId, SecurityProtocol = s.SecurityProtocol, SaslMechanism = s.SaslMechanism, SaslUsername = s.SaslUsername, SaslPassword = null, SslCaLocation = s.SslCaLocation, PollIntervalSeconds = s.PollIntervalSeconds, BatchSize = s.BatchSize, MessageTimeoutMs = s.MessageTimeoutMs }));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenEnabledWithoutSslCaLocation()
    {
        var s = CreateValidEnabled();
        Assert.False(KafkaSettings.IsValid(new KafkaSettings { Enabled = true, BootstrapServers = s.BootstrapServers, Topic = s.Topic, ClientId = s.ClientId, SecurityProtocol = s.SecurityProtocol, SaslMechanism = s.SaslMechanism, SaslUsername = s.SaslUsername, SaslPassword = s.SaslPassword, SslCaLocation = null, PollIntervalSeconds = s.PollIntervalSeconds, BatchSize = s.BatchSize, MessageTimeoutMs = s.MessageTimeoutMs }));
    }

    [Fact]
    public void IsValid_ReturnsFalse_WhenDisabledButPollIntervalInvalid()
    {
        var settings = new KafkaSettings { Enabled = false, PollIntervalSeconds = 0 };

        Assert.False(KafkaSettings.IsValid(settings));
    }
}