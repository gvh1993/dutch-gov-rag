using System.Data.Common;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OllamaSharp;
using OllamaSharp.Models;

namespace DutchGovRag.Infrastructure.Ollama;

/// <summary>
/// The language models, served by Ollama. Each has a connection string with its address and name,
/// such as <c>Endpoint=http://localhost:11434;Model=bge-m3</c>.
/// </summary>
internal static class OllamaModels
{
    /// <summary>
    /// Length of the vectors of bge-m3. It is part of the database schema, and vectors of different models cannot be
    /// compared: after a change of model, recreate the table and import the laws again.
    /// </summary>
    public const int EmbeddingDimensions = 1024;

    /// <summary>
    /// Tokens for the prompt and the answer together. Ollama silently drops the start of a longer prompt, which is
    /// where the instructions are. Five chunks of about 700 tokens and an answer fit easily.
    /// </summary>
    private const int ContextLength = 8192;

    /// <summary>On a CPU, a batch of embeddings or an answer can take minutes.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    /// <summary>Adds the model that turns text into vectors.</summary>
    public static IServiceCollection AddEmbeddingModel(this IServiceCollection services, IConfiguration configuration, string connectionName)
    {
        var model = services.AddOllamaHttpClient(configuration, connectionName);

        return services.AddTransient<IEmbeddingGenerator<string, Embedding<float>>>(provider =>
            CreateClient(provider, connectionName, model));
    }

    /// <summary>Adds the model that writes answers.</summary>
    public static IServiceCollection AddChatModel(this IServiceCollection services, IConfiguration configuration, string connectionName)
    {
        var model = services.AddOllamaHttpClient(configuration, connectionName);

        return services.AddTransient(provider => new ChatClientBuilder(CreateClient(provider, connectionName, model))
            .ConfigureOptions(options => options
                .AddOllamaOption(OllamaOption.NumCtx, ContextLength)
                // Reasoning first makes a small model much slower on a CPU, for questions that are answered by one or two articles.
                .AddOllamaOption(OllamaOption.Think, false))
            .Build());
    }

    private static OllamaApiClient CreateClient(IServiceProvider provider, string connectionName, string model) =>
        new(provider.GetRequiredService<IHttpClientFactory>().CreateClient(connectionName), model);

    /// <returns>The name of the model.</returns>
    private static string AddOllamaHttpClient(this IServiceCollection services, IConfiguration configuration, string connectionName)
    {
        var settings = new DbConnectionStringBuilder
        {
            ConnectionString = configuration.GetConnectionString(connectionName)
                ?? throw new InvalidOperationException($"Connection string '{connectionName}' is missing."),
        };
        var endpoint = new Uri((string)settings["Endpoint"]);

        services.AddHttpClient(connectionName, client =>
        {
            client.BaseAddress = endpoint;
            client.Timeout = Timeout;
        });

        return (string)settings["Model"];
    }
}
