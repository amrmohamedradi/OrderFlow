using System.Diagnostics;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using OrderFlow.BuildingBlocks.Observability;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOrderFlowTelemetry(builder.Configuration, "api-gateway");

builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddHealthChecks();

// Every order sends an email and the API is anonymous, so writes are limited per client IP.
var writesPerMinute = builder.Configuration.GetValue("RateLimiting:WritesPerMinute", 20);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)
            ? RateLimitPartition.GetNoLimiter("reads")
            : RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = writesPerMinute,
                    Window = TimeSpan.FromMinutes(1)
                }));
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRateLimiter();

// Lets a caller look its request up in Jaeger.
app.Use((context, next) =>
{
    if (Activity.Current is { Recorded: true } activity)
        context.Response.Headers["X-Trace-Id"] = activity.TraceId.ToString();
    return next();
});

app.MapHealthChecks("/health/live");
app.MapReverseProxy();

app.Run();
