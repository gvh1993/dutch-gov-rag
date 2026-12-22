using System.Data.Common;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OllamaSharp;

namespace DutchGovRag.Infrastructure.Embeddings;

/// <summary>The model that turns text into vectors, served by Ollama.</summary>
internal static class EmbeddingModel
{
    /// <summary>
    /// Length of the vectors of bge-m3. It is part of the database schema, and vectors of different models cannot be
    /// compared: after a change of model, recreate the table and import the laws again.
    /// </summary>
    public const int Dimensions = 1024;

    /// <summary>Embedding a batch on a CPU can take minutes on a slow machine.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    /// <summary>Reads the address and model from a connection string: <c>Endpoint=http://localhost:11434;Model=bge-m3</c>.</summary>
    public static IServiceCollection AddEmbeddingModel(this IServiceCollection services, IConfiguration configuration, string connectionName)
    {
        var settings = new DbConnectionStringBuilder
        {
            ConnectionString = configuration.GetConnectionString(connectionName)
                ?? throw new InvalidOperationException($"Connection string '{connectionName}' is missing."),
        };
        var endpoint = new Uri((string)settings["Endpoint"]);
        var model = (string)settings["Model"];

        services.AddHttpClient(connectionName, client =>
        {
            client.BaseAddress = endpoint;
            client.Timeout = Timeout;
        });

        services.AddTransient<IEmbeddingGenerator<string, Embedding<float>>>(provider =>
            new OllamaApiClient(provider.GetRequiredService<IHttpClientFactory>().CreateClient(connectionName), model));

        return services;
    }
}
