using DutchGovRag.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace DutchGovRag.Api.Health;

internal static class HealthEndpoints
{
    /// <summary>
    /// Maps the probes for the orchestrator:
    /// <c>/health/live</c> only shows that the process responds, so an outage of the database does not restart the API;
    /// <c>/health/ready</c> also checks the dependencies.
    /// </summary>
    public static void MapHealthEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        routes.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(InfrastructureServiceCollection.ReadyTag),
        });
    }
}
