using DutchGovRag.Api.Health;
using DutchGovRag.Infrastructure;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace DutchGovRag.Api.Telemetry;

internal static class TelemetryExtensions
{
    /// <summary>Standard OpenTelemetry setting. Aspire sets it to the address of its dashboard.</summary>
    private const string EndpointSetting = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>
    /// Records traces, metrics and logs with OpenTelemetry. They are only sent when an endpoint is configured, so by
    /// default nothing leaves the process.
    /// </summary>
    public static void AddTelemetry(this WebApplicationBuilder builder)
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        var telemetry = builder.Services.AddOpenTelemetry()
            .WithTracing(tracing => tracing
                .AddSource(InfrastructureServiceCollection.ModelTelemetryName)
                .AddAspNetCoreInstrumentation(options =>
                {
                    // Probes run every few seconds and would hide the real requests.
                    options.Filter = context => !context.Request.Path.StartsWithSegments(HealthEndpoints.PathPrefix);
                    // The query string of a search is a question, which can contain personal data. It is masked by
                    // default, but Aspire turns that off.
                    options.EnrichWithHttpRequest = (activity, _) => activity.SetTag("url.query", null);
                })
                .AddHttpClientInstrumentation()
                .AddNpgsql())
            .WithMetrics(metrics => metrics
                .AddMeter(InfrastructureServiceCollection.ModelTelemetryName)
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddNpgsqlInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration[EndpointSetting]))
        {
            telemetry.UseOtlpExporter();
        }
    }
}
