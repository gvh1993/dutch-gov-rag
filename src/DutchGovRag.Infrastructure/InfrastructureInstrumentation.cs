using DutchGovRag.Infrastructure.Ollama;
using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace DutchGovRag.Infrastructure;

/// <summary>
/// Tells OpenTelemetry which traces and metrics the adapters of this layer produce, so the host does not need to know
/// which database or models are behind them. The host decides what else is recorded and where everything is sent.
/// </summary>
public static class InfrastructureInstrumentation
{
    public static TracerProviderBuilder AddInfrastructureInstrumentation(this TracerProviderBuilder tracing) =>
        tracing
            .AddSource(OllamaModels.TelemetryName)
            .AddNpgsql();

    public static MeterProviderBuilder AddInfrastructureInstrumentation(this MeterProviderBuilder metrics) =>
        metrics
            .AddMeter(OllamaModels.TelemetryName)
            .AddNpgsqlInstrumentation();
}
