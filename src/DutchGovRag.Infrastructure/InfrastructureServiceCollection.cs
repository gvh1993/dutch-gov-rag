using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Application.Features.SearchQuestions;
using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Infrastructure.Bwb;
using DutchGovRag.Infrastructure.Ollama;
using DutchGovRag.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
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

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is missing.");

        // Registered through a factory, so the container disposes the data source and its connection pool.
        services.AddSingleton(_ =>
        {
            var builder = new NpgsqlDataSourceBuilder(connectionString)
                .ConfigureTracing(tracing => tracing.ConfigureCommandFilter(command => command.CommandText != VectorStoreHealthCheck.Query));
            builder.UseVector();

            return builder.Build();
        });

        // A factory, because a context belongs to one operation and the store lives as long as the application.
        services.AddDbContextFactory<RagDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>(), npgsql => npgsql.UseVector()));

        services.AddSingleton<PostgresChunkStore>();
        services.AddSingleton<IChunkWriter>(provider => provider.GetRequiredService<PostgresChunkStore>());
        services.AddSingleton<IChunkSearch>(provider => provider.GetRequiredService<PostgresChunkStore>());
        services.AddSingleton<IImportedLaws>(provider => provider.GetRequiredService<PostgresChunkStore>());
        services.AddSingleton<ISearchQuestionStore>(provider => provider.GetRequiredService<PostgresChunkStore>());
        services.AddScoped<IWooRequestStore, PostgresWooRequestStore>();

        services.AddEmbeddingModel(configuration, EmbeddingsConnectionStringName);
        services.AddChatModel(configuration, ChatConnectionStringName);

        services.AddHealthChecks()
            .AddCheck<VectorStoreHealthCheck>("vector-store", tags: [ReadyTag]);

        services.AddHttpClient<ILawSource, BwbLawSource>(client => client.BaseAddress = BwbLawSource.BaseAddress);

        return services;
    }

    /// <summary>Creates the database schema, or updates an older one, with the migrations that have not run yet.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var context = await services.GetRequiredService<IDbContextFactory<RagDbContext>>().CreateDbContextAsync(cancellationToken);
        await DatabaseMigrator.MigrateAsync(context, cancellationToken);
    }
}
