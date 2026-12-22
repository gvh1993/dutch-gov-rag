using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>
/// Checks that PostgreSQL is reachable and offers the pgvector extension. A plain PostgreSQL server accepts
/// connections too, but cannot store embeddings, so a connection test alone is not enough.
/// </summary>
internal sealed class VectorStoreHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand(
                "SELECT EXISTS (SELECT 1 FROM pg_available_extensions WHERE name = 'vector')");

            return await command.ExecuteScalarAsync(cancellationToken) is true
                ? HealthCheckResult.Healthy()
                : new HealthCheckResult(context.Registration.FailureStatus, "The pgvector extension is not available.");
        }
        catch (NpgsqlException exception)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "PostgreSQL is not reachable.", exception);
        }
    }
}
