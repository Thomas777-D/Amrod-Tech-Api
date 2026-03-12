using RabbitMQ.Client;

namespace Api.Infrastructure.Messaging;


public static class RabbitMqTopology
{
    public const string Exchange               = "sadc.oms";
    public const string DeadLetterExchange     = "sadc.oms.dlx";
    public const string OrderCreatedQueue      = "orders.created";
    public const string DeadLetterQueue        = "orders.dead-letter";
    public const string RoutingKeyOrderCreated = "order.created";

    public static async Task DeclareTopologyAsync(IChannel channel)
    {

        await channel.ExchangeDeclareAsync(
            exchange: Exchange, type: ExchangeType.Topic,
            durable: true, autoDelete: false);


        await channel.ExchangeDeclareAsync(
            exchange: DeadLetterExchange, type: ExchangeType.Fanout,
            durable: true, autoDelete: false);

        await channel.QueueDeclareAsync(
            queue: DeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(DeadLetterQueue, DeadLetterExchange, routingKey: string.Empty);

        
        var args = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = DeadLetterExchange,
            ["x-message-ttl"]          = 86_400_000   
        };
        await channel.QueueDeclareAsync(
            queue: OrderCreatedQueue, durable: true,
            exclusive: false, autoDelete: false, arguments: args);
        await channel.QueueBindAsync(OrderCreatedQueue, Exchange, RoutingKeyOrderCreated);
    }
}


public class RabbitMqConnectionManager : IAsyncDisposable
{
    private IConnection?  _connection;
    private IChannel?     _channel;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    private readonly ConnectionFactory                  _factory;
    private readonly ILogger<RabbitMqConnectionManager> _logger;

    public RabbitMqConnectionManager(
        IConfiguration config,
        ILogger<RabbitMqConnectionManager> logger)
    {
        _logger  = logger;
        _factory = new ConnectionFactory
        {
            HostName    = config["RabbitMQ:Host"]        ?? "localhost",
            Port        = int.Parse(config["RabbitMQ:Port"] ?? "5672"),
            UserName    = config["RabbitMQ:Username"]    ?? "guest",
            Password    = config["RabbitMQ:Password"]    ?? "guest",
            VirtualHost = config["RabbitMQ:VirtualHost"] ?? "/",
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval  = TimeSpan.FromSeconds(5),
            RequestedHeartbeat       = TimeSpan.FromSeconds(60)
        };
    }


    public async Task<IChannel> GetChannelAsync(CancellationToken ct = default)
    {
        await _semaphore.WaitAsync(ct);
        try
        {
            if (_connection is null || !_connection.IsOpen)
            {
                _connection = await _factory.CreateConnectionAsync("sadc-oms-api", ct);
                _logger.LogInformation("RabbitMQ connection established to {Host}", _factory.HostName);
                _channel = null; 
            }

            if (_channel is null || !_channel.IsOpen)
            {
                _channel = await _connection.CreateChannelAsync(
                    new CreateChannelOptions(
                        publisherConfirmationsEnabled: true,
                        publisherConfirmationTrackingEnabled: true),
                    ct);

                await RabbitMqTopology.DeclareTopologyAsync(_channel);
                _logger.LogInformation("RabbitMQ channel created with publisher confirms enabled");
            }

            return _channel;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
        {
            await _channel.CloseAsync();
            _channel.Dispose();
        }
        if (_connection is not null)
        {
            await _connection.CloseAsync();
            _connection.Dispose();
        }
    }
}
