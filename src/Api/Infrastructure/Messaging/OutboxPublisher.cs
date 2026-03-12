using System.Text;
using System.Text.Json;
using Api.Data;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

namespace Api.Infrastructure.Messaging;


public class OutboxPublisher(
    IServiceScopeFactory        scopeFactory,
    RabbitMqConnectionManager   mqManager,
    ILogger<OutboxPublisher>    logger) : BackgroundService
{
    private const int BatchSize  = 50;
    private const int MaxRetries = 5;

    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan[] BackoffDelays =
    [
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(30),
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5)
    ];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("OutboxPublisher started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "OutboxPublisher batch failed — will retry after polling interval");
            }

            await Task.Delay(PollingInterval, stoppingToken);
        }

        logger.LogInformation("OutboxPublisher stopped");
    }

    private async Task PublishBatchAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTime.UtcNow;
        var messages = await db.OutboxMessages
            .Where(m => m.ProcessedAtUtc == null && !m.IsDead && m.OccurredAtUtc <= now)
            .OrderBy(m => m.OccurredAtUtc)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (!messages.Any()) return;

        var channel = await mqManager.GetChannelAsync(ct);

        logger.LogDebug("OutboxPublisher: processing {Count} message(s)", messages.Count);

        foreach (var msg in messages)
        {
            try
            {
                var props = new BasicProperties
                {
                    Persistent = true,          // survives broker restart
                    MessageId  = msg.Id.ToString(),
                    Type       = msg.Type,
                    Headers    = new Dictionary<string, object?>
                    {
                        ["aggregate-type"] = msg.AggregateType,
                        ["aggregate-id"]   = msg.AggregateId.ToString(),
                        ["version"]        = (object)msg.Version,
                        ["occurred-at"]    = msg.OccurredAtUtc.ToString("O")
                    }
                };

                var routingKey = msg.Type switch
                {
                    "OrderCreated" => RabbitMqTopology.RoutingKeyOrderCreated,
                    _              => msg.Type.ToLower()
                };

                var body = Encoding.UTF8.GetBytes(msg.Payload);

                await channel.BasicPublishAsync(
                    exchange:         RabbitMqTopology.Exchange,
                    routingKey:       routingKey,
                    mandatory:        false,
                    basicProperties:  props,
                    body:             body,
                    cancellationToken: ct);

                msg.ProcessedAtUtc = DateTime.UtcNow;

                logger.LogInformation(
                    "Outbox {MessageId} ({Type}) published for aggregate {AggregateId}",
                    msg.Id, msg.Type, msg.AggregateId);
            }
            catch (Exception ex)
            {
                msg.RetryCount++;

                if (msg.RetryCount >= MaxRetries)
                {
                    msg.IsDead = true;
                    logger.LogError(ex,
                        "Outbox {MessageId} exceeded {Max} retries — marked dead",
                        msg.Id, MaxRetries);
                }
                else
                {
                    var delay = BackoffDelays[Math.Min(msg.RetryCount - 1, BackoffDelays.Length - 1)];
                    msg.OccurredAtUtc = DateTime.UtcNow.Add(delay);

                    logger.LogWarning(ex,
                        "Outbox {MessageId} failed (attempt {Attempt}/{Max}), next retry after {Delay}",
                        msg.Id, msg.RetryCount, MaxRetries, delay);
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
