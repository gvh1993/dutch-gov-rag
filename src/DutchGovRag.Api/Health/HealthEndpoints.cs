using DutchGovRag.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace DutchGovRag.Api.Health;

internal static class HealthEndpoints
{
    /// <summary>Start of the path of every probe.</summary>
    public const string PathPrefix = "/health";

    /// <summary>
    /// Maps the probes for the orchestrator:
    /// <c>/health/live</c> only shows that the process responds, so an outage of the database does not restart the API;
    /// <c>/health/ready</c> also checks the dependencies. They need no login, because an orchestrator has none.
    /// </summary>
    public static void MapHealthEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapHealthChecks($"{PathPrefix}/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        routes.MapHealthChecks($"{PathPrefix}/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(InfrastructureServiceCollection.ReadyTag),
        }).AllowAnonymous();
    }
}
