using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Infrastructure.Bwb;
using DutchGovRag.Infrastructure.Ollama;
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

    /// <summary>Name of the connection string of the embedding model, also used by the AppHost.</summary>
    public const string EmbeddingsConnectionStringName = "embeddings";

    /// <summary>Name of the connection string of the chat model, also used by the AppHost.</summary>
    public const string ChatConnectionStringName = "chat";

    /// <summary>Tag of the health checks that must pass before the service receives traffic.</summary>
    public const string ReadyTag = "ready";

    /// <summary>Name of the traces and metrics of the language models: which model, how long, and how many tokens.</summary>
    public const string ModelTelemetryName = "DutchGovRag.Models";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is missing.");

        // Registered through a factory, so the container disposes the data source and its connection pool.
        services.AddSingleton(_ => new NpgsqlDataSourceBuilder(connectionString)
            .ConfigureTracing(tracing => tracing.ConfigureCommandFilter(command => command.CommandText != VectorStoreHealthCheck.Query))
            .Build());

        services.AddSingleton<PostgresChunkStore>();
        services.AddSingleton<IChunkWriter>(provider => provider.GetRequiredService<PostgresChunkStore>());
        services.AddSingleton<IChunkSearch>(provider => provider.GetRequiredService<PostgresChunkStore>());

        services.AddEmbeddingModel(configuration, EmbeddingsConnectionStringName);
        services.AddChatModel(configuration, ChatConnectionStringName);

        services.AddHealthChecks()
            .AddCheck<VectorStoreHealthCheck>("vector-store", tags: [ReadyTag]);

        services.AddHttpClient<ILawSource, BwbLawSource>(client => client.BaseAddress = BwbLawSource.BaseAddress);

        return services;
    }

    /// <summary>Creates the database schema when it does not exist yet.</summary>
    public static Task CreateDatabaseSchemaAsync(this IServiceProvider services, CancellationToken cancellationToken = default) =>
        services.GetRequiredService<PostgresChunkStore>().CreateSchemaAsync(cancellationToken);
}
