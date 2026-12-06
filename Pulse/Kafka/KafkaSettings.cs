using KafkaSaslMechanism = Confluent.Kafka.SaslMechanism;
using KafkaSecurityProtocol = Confluent.Kafka.SecurityProtocol;

namespace Pulse.Kafka;

public sealed class KafkaSettings
{
    public const string SectionName = "Kafka";

    public bool Enabled { get; init; }
    public string BootstrapServers { get; init; } = "";
    public string Topic { get; init; } = "pulse.order-events";
    public string ClientId { get; init; } = "pulse-api";
    public KafkaSecurityProtocol SecurityProtocol { get; init; } = KafkaSecurityProtocol.SaslSsl;
    public KafkaSaslMechanism SaslMechanism { get; init; } = KafkaSaslMechanism.ScramSha256;
    public string? SaslUsername { get; init; }
    public string? SaslPassword { get; init; }
    public string? SslCaLocation { get; init; }
    public int PollIntervalSeconds { get; init; } = 2;
    public int BatchSize { get; init; } = 50;
    public int MessageTimeoutMs { get; init; } = 10000;

    public static bool IsValid(KafkaSettings settings)
    {
        if (settings.PollIntervalSeconds < 1 || settings.PollIntervalSeconds > 60)
        {
            return false;
        }

        if (settings.BatchSize < 1 || settings.BatchSize > 500)
        {
            return false;
        }

        if (settings.MessageTimeoutMs < 1000 || settings.MessageTimeoutMs > 60000)
        {
            return false;
        }

        if (!settings.Enabled)
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(settings.BootstrapServers)
            && !string.IsNullOrWhiteSpace(settings.Topic)
            && !string.IsNullOrWhiteSpace(settings.ClientId)
            && !string.IsNullOrWhiteSpace(settings.SaslUsername)
            && !string.IsNullOrWhiteSpace(settings.SaslPassword)
            && !string.IsNullOrWhiteSpace(settings.SslCaLocation);
    }
}
