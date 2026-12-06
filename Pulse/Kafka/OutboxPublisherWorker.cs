using System.Globalization;
using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulse.Data;
using Pulse.Orders;

namespace Pulse.Kafka;

public sealed class OutboxPublisherWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<KafkaSettings> kafkaOptions,
    TimeProvider timeProvider,
    ILogger<OutboxPublisherWorker> logger) : BackgroundService
{
    private sealed record OutboxMessageToPublish(
        Guid Id,
        string EventName,
        string Payload,
        DateTimeOffset OccurredAt);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = kafkaOptions.Value;

        if (!settings.Enabled)
        {
            logger.LogInformation("Kafka publisher is disabled.");
            return;
        }

        IProducer<string, string> producer;

        try
        {
            producer = BuildProducer(settings);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kafka publisher could not start.");
            return;
        }

        using (producer)
        using (var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.PollIntervalSeconds), timeProvider))
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(producer, settings, stoppingToken);

                try
                {
                    if (!await timer.WaitForNextTickAsync(stoppingToken))
                    {
                        return;
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }
    }

    private async Task RunOnceAsync(
        IProducer<string, string> producer,
        KafkaSettings settings,
        CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var messages = await db.OutboxMessages.AsNoTracking()
                .Where(m => m.PublishedAt == null)
                .OrderBy(m => m.OccurredAt)
                .ThenBy(m => m.Id)
                .Take(settings.BatchSize)
                .Select(m => new OutboxMessageToPublish(
                    m.Id,
                    m.EventName,
                    m.Payload,
                    m.OccurredAt))
                .ToListAsync(cancellationToken);

            foreach (var message in messages)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                string key;

                try
                {
                    key = GetMessageKey(message.Payload, message.Id);
                }
                catch (JsonException ex)
                {
                    logger.LogError(ex, "Outbox message {MessageId} has invalid JSON; leaving it unpublished.", message.Id);
                    continue;
                }

                var kafkaMessage = new Message<string, string>
                {
                    Key = key,
                    Value = message.Payload,
                    Headers = new Headers
                    {
                        { "event-id", Encoding.UTF8.GetBytes(message.Id.ToString("D")) },
                        { "event-name", Encoding.UTF8.GetBytes(message.EventName) },
                        { "occurred-at", Encoding.UTF8.GetBytes(message.OccurredAt.ToString("O", CultureInfo.InvariantCulture)) },
                        { "content-type", Encoding.UTF8.GetBytes("application/json") }
                    }
                };

                try
                {
                    await producer.ProduceAsync(settings.Topic, kafkaMessage, cancellationToken);
                }
                catch (ProduceException<string, string> ex)
                {
                    logger.LogError(
                        ex,
                        "Could not publish outbox message {MessageId} ({EventName}) to Kafka topic {Topic}.",
                        message.Id,
                        message.EventName,
                        settings.Topic);
                    break;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "Could not publish outbox message {MessageId} ({EventName}) to Kafka topic {Topic}.",
                        message.Id,
                        message.EventName,
                        settings.Topic);
                    break;
                }

                try
                {
                    var publishedAt = timeProvider.GetUtcNow();

                    await db.OutboxMessages
                        .Where(m => m.Id == message.Id && m.PublishedAt == null)
                        .ExecuteUpdateAsync(
                            setters => setters.SetProperty(m => m.PublishedAt, publishedAt),
                            cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "Kafka accepted outbox message {MessageId}, but marking it published failed. It may be published again.",
                        message.Id);
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kafka publish cycle failed.");
        }
    }

    private string GetMessageKey(string payload, Guid messageId)
    {
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;

        if (root.ValueKind == JsonValueKind.Object)
        {
            var orderId = GetGuid(root, "OrderId");

            if (orderId is not null)
            {
                return orderId.Value.ToString("D");
            }

            var riderId = GetGuid(root, "RiderId");

            if (riderId is not null)
            {
                return riderId.Value.ToString("D");
            }
        }

        logger.LogWarning(
            "Outbox message {MessageId} has no valid OrderId or RiderId; using the message id as the Kafka key.",
            messageId);

        return messageId.ToString("D");
    }

    private static Guid? GetGuid(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.String
            && Guid.TryParse(value.GetString(), out var id)
            ? id
            : null;
    }

    private static IProducer<string, string> BuildProducer(KafkaSettings settings)
    {
        var config = new ProducerConfig
        {
            BootstrapServers = settings.BootstrapServers,
            ClientId = settings.ClientId,
            SecurityProtocol = settings.SecurityProtocol,
            SaslMechanism = settings.SaslMechanism,
            SaslUsername = settings.SaslUsername,
            SaslPassword = settings.SaslPassword,
            SslCaLocation = settings.SslCaLocation,
            Acks = Acks.All,
            EnableIdempotence = true,
            MessageTimeoutMs = settings.MessageTimeoutMs
        };

        return new ProducerBuilder<string, string>(config).Build();
    }
}
