using MassTransit;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using OrderFlow.BuildingBlocks.Messaging.Correlation;
using OrderFlow.BuildingBlocks.Messaging.DependencyInjection;
using OrderFlow.BuildingBlocks.Messaging.HealthChecks;
using OrderFlow.BuildingBlocks.Observability;
using OrderFlow.InventoryService.API.Consumers;
using OrderFlow.InventoryService.API.Data;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{CorrelationId}] {Message:lj}{NewLine}{Exception}"));

builder.Services.AddOrderFlowTelemetry(builder.Configuration, "inventory-service");
builder.Services.AddCorrelationId();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<InventoryDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<StockStore>();

builder.Services.AddMessaging(builder.Configuration, x =>
{
    x.AddConsumer<StockConsumer, StockConsumerDefinition>();
    x.AddEntityFrameworkOutbox<InventoryDbContext>(o =>
    {
        o.UseSqlServer();
        o.UseBusOutbox();
    });
});

builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy("Application process is alive"), tags: ["live"])
    .AddDbContextCheck<InventoryDbContext>("database", tags: ["ready"])
    .AddRabbitMqHealthCheck(builder.Configuration, "rabbitmq", tags: ["ready"]);

var app = builder.Build();

// Compose waits for SQL Server to be healthy first; if it is still not reachable, fail and let the host restart us.
using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.MigrateAsync();

app.UseCorrelationId();
app.UseSerilogRequestLogging();
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.RoutePrefix = "docs";
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "OrderFlow Inventory Service API v1");
});

app.MapGet("/api/products", async (InventoryDbContext db, CancellationToken cancellationToken) =>
    await db.Products.AsNoTracking().OrderByDescending(x => x.Available).ThenBy(x => x.Name).ToListAsync(cancellationToken));

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live"),
    ResponseWriter = HealthCheckResponseWriter.WriteResponse
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = HealthCheckResponseWriter.WriteResponse
});

app.Run();
