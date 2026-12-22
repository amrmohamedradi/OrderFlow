using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace OrderFlow.BuildingBlocks.Observability;

public static class TelemetryExtensions
{
    /// <summary>For spans the libraries do not create themselves, such as sending an email.</summary>
    public static readonly ActivitySource Source = new("OrderFlow");

    /// <summary>
    /// Sends traces to the collector in OTEL_EXPORTER_OTLP_ENDPOINT. Does nothing when it is not set,
    /// so tests and hosting without a collector are unaffected.
    /// SQL queries are left out on purpose: inbox and outbox bookkeeping would be three quarters of the spans.
    /// </summary>
    public static IServiceCollection AddOrderFlowTelemetry(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName)
    {
        if (string.IsNullOrEmpty(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            return services;

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing => tracing
                .AddSource(Source.Name)
                .AddSource("MassTransit")
                .AddAspNetCoreInstrumentation(options => options.Filter = IsApiRequest)
                .AddHttpClientInstrumentation()
                .AddOtlpExporter());

        return services;
    }

    // Health checks, Swagger and static files would bury the interesting traces.
    private static bool IsApiRequest(HttpContext context) => context.Request.Path.StartsWithSegments("/api");
}
