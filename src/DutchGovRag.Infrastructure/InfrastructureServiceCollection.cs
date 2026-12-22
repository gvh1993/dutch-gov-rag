using DutchGovRag.Application.Features.Ingestion;
using DutchGovRag.Infrastructure.Bwb;
using DutchGovRag.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace DutchGovRag.Infrastructure;

/// <summary>Registers the adapters of this layer.</summary>
public static class InfrastructureServiceCollection
{
    /// <summary>Name of the connection string. The Aspire AppHost uses the same name for its database resource.</summary>
    public const string ConnectionStringName = "ragdb";

    /// <summary>Tag of the health checks that must pass before the service receives traffic.</summary>
    public const string ReadyTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is missing.");

        // Registered through a factory, so the container disposes the data source and its connection pool.
        services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));

        services.AddHealthChecks()
            .AddCheck<VectorStoreHealthCheck>("vector-store", tags: [ReadyTag]);

        services.AddHttpClient<ILawSource, BwbLawSource>(client => client.BaseAddress = BwbLawSource.BaseAddress);

        return services;
    }
}
