using System.Threading.RateLimiting;
using Api.Application.Customers;
using Api.Application.FX;
using Api.Application.Orders;
using Api.Application.Reports;
using Api.Data;
using Api.Infrastructure.Auth;
using Api.Infrastructure.Messaging;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;


Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId} {Message:lj}{NewLine}{Exception}")
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((ctx, services, cfg) => cfg
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console());

    var config = builder.Configuration;
    var services = builder.Services;

    
    services.AddDbContext<AppDbContext>(opt =>
        opt.UseSqlServer(
            config.GetConnectionString("DefaultConnection"),
            sql => sql.EnableRetryOnFailure(3)));

    
    var useMockJwt = config.GetValue<bool>("Auth:UseMockJwt");
    if (useMockJwt)
    {
        services.AddAuthentication("MockJwt")
            .AddScheme<AuthenticationSchemeOptions, MockJwtAuthHandler>("MockJwt", _ => { });
    }
    else
    {
        
        services.AddAuthentication("Bearer")
            .AddJwtBearer(opt =>
            {
                opt.Authority = config["AzureAd:Authority"];
                opt.Audience = config["AzureAd:Audience"];
            });
    }

    services.AddAuthorization(AuthPolicies.AddPolicies);

    
    services.AddScoped<ICustomerService, CustomerService>();
    services.AddScoped<IOrderService, OrderService>();
    services.AddScoped<IReportService, ReportService>();
    services.AddScoped<IFxConversionService, FxConversionService>();
    services.AddSingleton<IFxRatesProvider, MockedFxRatesProvider>();
    services.AddMemoryCache();

    services.AddSingleton<RabbitMqConnectionManager>();
    services.AddHostedService<OutboxPublisher>();

    services.AddControllers();
    services.AddEndpointsApiExplorer();
    services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "SADC Order Management API",
            Version = "v1",
            Description = "Senior Developer Assessment — SADC OMS"
        });
        c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            Description = "Dev: use 'mock-reader', 'mock-writer', or 'mock-admin'"
        });
        c.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            }] = []
        });
        var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
        var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
        if (File.Exists(xmlPath)) c.IncludeXmlComments(xmlPath);
    });

    services.AddRateLimiter(opt =>
    {
        opt.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
            RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 100,
                    Window = TimeSpan.FromMinutes(1),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 5
                }));
        opt.RejectionStatusCode = 429;
    });

    services.AddHealthChecks()
        .AddSqlServer(config.GetConnectionString("DefaultConnection") ?? string.Empty, name: "sqlserver")
        .AddAsyncCheck("rabbitmq", async ct =>
        {
            try
            {
                var mgr     = services.BuildServiceProvider().GetRequiredService<RabbitMqConnectionManager>();
                var channel = await mgr.GetChannelAsync(ct);
                return channel.IsOpen
                    ? Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy("RabbitMQ connected")
                    : Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Unhealthy("RabbitMQ channel closed");
            }
            catch (Exception ex)
            {
                return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Unhealthy(ex.Message);
            }
        });

    services.AddOpenTelemetry()
        .WithTracing(tracing => tracing
            .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("sadc-oms-api"))
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddEntityFrameworkCoreInstrumentation()
            .AddConsoleExporter());

    services.AddCors(opt => opt.AddDefaultPolicy(p =>
        p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

    var app = builder.Build();


    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.Migrate();
    }

    app.UseSerilogRequestLogging();

    app.Use(async (ctx, next) =>
    {
        ctx.Response.Headers.Append("X-Content-Type-Options", "nosniff");
        ctx.Response.Headers.Append("X-Frame-Options", "DENY");
        ctx.Response.Headers.Append("Referrer-Policy", "no-referrer");
        await next();
    });

    app.UseCors();
    app.UseRateLimiter();

    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "SADC OMS v1"));

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();

    app.MapHealthChecks("/healthz");
    app.MapHealthChecks("/readiness");

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application startup failed");
    throw;
}
finally
{
    Log.CloseAndFlush();
}
