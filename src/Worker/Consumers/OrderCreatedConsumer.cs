using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Events;

namespace Worker.Consumers;


public class OrderCreatedConsumer(
    IChannel                         channel,
    IHttpClientFactory               httpClientFactory,
    ILogger<OrderCreatedConsumer>    logger) : IAsyncDisposable
{
    
    private readonly HashSet<string> _processedIds = new();
    private const int MaxDeliveryCount = 3;

    public async Task StartConsumingAsync(string queueName, CancellationToken ct = default)
    {
        
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken: ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, ea) => HandleAsync(ea, ct);

        await channel.BasicConsumeAsync(
            queue: queueName,
            autoAck: false,         
            consumer: consumer,
            cancellationToken: ct);

        logger.LogInformation("OrderCreatedConsumer listening on '{Queue}'", queueName);
    }

    private async Task HandleAsync(BasicDeliverEventArgs ea, CancellationToken ct)
    {
        var messageId    = ea.BasicProperties.MessageId ?? Guid.NewGuid().ToString();
        var deliveryTag  = ea.DeliveryTag;

       
        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["MessageId"]   = messageId,
            ["DeliveryTag"] = deliveryTag
        });

        try
        {
           
            if (_processedIds.Contains(messageId))
            {
                logger.LogWarning("Duplicate message {MessageId} — acking without reprocessing", messageId);
                await channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken: ct);
                return;
            }

           
            var body = Encoding.UTF8.GetString(ea.Body.ToArray());
            var evt  = JsonSerializer.Deserialize<OrderCreatedEvent>(body)
                       ?? throw new InvalidOperationException("Failed to deserialize OrderCreatedEvent");

            logger.LogInformation(
                "Processing OrderCreated: OrderId={OrderId} Customer={CustomerId} {Total} {Currency}",
                evt.OrderId, evt.CustomerId, evt.TotalAmount, evt.CurrencyCode);

           
            await SimulateFulfillmentAsync(evt, ct);

           
            await UpdateOrderStatusAsync(evt.OrderId, "Paid",      $"worker-paid-{evt.OrderId}",      ct);
            await UpdateOrderStatusAsync(evt.OrderId, "Fulfilled",  $"worker-fulfill-{evt.OrderId}",  ct);

           
            _processedIds.Add(messageId);
            await channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken: ct);

            logger.LogInformation("OrderCreated {MessageId} processed and acked", messageId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing message {MessageId}", messageId);

            // Check how many times this message has already been dead-lettered
            var deathCount = GetDeathCount(ea.BasicProperties);

            if (deathCount >= MaxDeliveryCount)
            {
               
                logger.LogError(
                    "Message {MessageId} exceeded {Max} retries — routing to DLQ",
                    messageId, MaxDeliveryCount);

                await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: false, cancellationToken: ct);
            }
            else
            {
               
                await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: true, cancellationToken: ct);
            }
        }
    }

    private static async Task SimulateFulfillmentAsync(OrderCreatedEvent evt, CancellationToken ct)
    {
       
        await Task.Delay(Random.Shared.Next(100, 500), ct);
      
    }

    private async Task UpdateOrderStatusAsync(Guid orderId, string newStatus, string idempotencyKey, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient("ApiClient");

        var request = new HttpRequestMessage(HttpMethod.Put, $"/api/orders/{orderId}/status")
        {
            Content = JsonContent.Create(new { Status = newStatus })
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        request.Headers.Add("Authorization",   "Bearer mock-writer");

        var response = await client.SendAsync(request, ct);

       
        if (!response.IsSuccessStatusCode &&
            response.StatusCode != System.Net.HttpStatusCode.Conflict)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                $"API status update failed: {response.StatusCode} — {body}");
        }

        logger.LogInformation("Order {OrderId} transitioned to {Status}", orderId, newStatus);
    }

    private static int GetDeathCount(IReadOnlyBasicProperties props)
    {
        if (props.Headers?.TryGetValue("x-death", out var xDeath) == true &&
            xDeath is List<object> deaths)
            return deaths.Count;
        return 0;
    }

    public async ValueTask DisposeAsync()
    {
        if (channel is not null)
        {
            await channel.CloseAsync();
            channel.Dispose();
        }
    }
}
