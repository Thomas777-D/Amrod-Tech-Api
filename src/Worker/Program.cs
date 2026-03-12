using RabbitMQ.Client;
using Serilog;
using Serilog.Events;
using Worker.Consumers;


Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSerilog((_, cfg) => cfg
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}"));

var config = builder.Configuration;


builder.Services.AddSingleton<IConnection>(sp =>
{
    var factory = new ConnectionFactory
    {
        HostName    = config["RabbitMQ:Host"]        ?? "localhost",
        Port        = int.Parse(config["RabbitMQ:Port"] ?? "5672"),
        UserName    = config["RabbitMQ:Username"]    ?? "guest",
        Password    = config["RabbitMQ:Password"]    ?? "guest",
        AutomaticRecoveryEnabled = true,
        NetworkRecoveryInterval  = TimeSpan.FromSeconds(5)
    };

   
    return factory.CreateConnectionAsync("sadc-oms-worker")
                  .GetAwaiter().GetResult();
});

builder.Services.AddSingleton<IChannel>(sp =>
{
    var conn    = sp.GetRequiredService<IConnection>();
    var logger  = sp.GetRequiredService<ILogger<Program>>();

    var channel = conn.CreateChannelAsync().GetAwaiter().GetResult();

    channel.ExchangeDeclareAsync("sadc.oms",     ExchangeType.Topic,  durable: true).GetAwaiter().GetResult();
    channel.ExchangeDeclareAsync("sadc.oms.dlx", ExchangeType.Fanout, durable: true).GetAwaiter().GetResult();

    channel.QueueDeclareAsync("orders.dead-letter", durable: true, exclusive: false, autoDelete: false)
           .GetAwaiter().GetResult();
    channel.QueueBindAsync("orders.dead-letter", "sadc.oms.dlx", string.Empty)
           .GetAwaiter().GetResult();

    var args = new Dictionary<string, object?>
    {
        ["x-dead-letter-exchange"] = "sadc.oms.dlx",
        ["x-message-ttl"]          = 86_400_000
    };
    channel.QueueDeclareAsync(
        queue: "orders.created", durable: true,
        exclusive: false, autoDelete: false, arguments: args)
        .GetAwaiter().GetResult();
    channel.QueueBindAsync("orders.created", "sadc.oms", "order.created")
           .GetAwaiter().GetResult();

    logger.LogInformation("RabbitMQ channel and topology ready");
    return channel;
});

builder.Services.AddHttpClient("ApiClient", client =>
{
    client.BaseAddress = new Uri(config["ApiBaseUrl"] ?? "http://localhost:5000");
    client.Timeout     = TimeSpan.FromSeconds(30);
});

builder.Services.AddSingleton<OrderCreatedConsumer>();
builder.Services.AddHostedService<WorkerHost>();

var host = builder.Build();
host.Run();

public class WorkerHost(
    OrderCreatedConsumer       consumer,
    ILogger<WorkerHost>        logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Worker host starting");
        await consumer.StartConsumingAsync("orders.created", stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Worker host stopping");
        await consumer.DisposeAsync();
        await base.StopAsync(cancellationToken);
    }
}
