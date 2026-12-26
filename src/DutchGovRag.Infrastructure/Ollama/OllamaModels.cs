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
/// <remarks>
/// The clients are singletons, because each one has its own meter. A client per request would restart the metrics every time.
/// </remarks>
internal static class OllamaModels
{
    /// <summary>
    /// Length of the vectors of bge-m3. It is part of the database schema, and vectors of different models cannot be
    /// compared: after a change of model, recreate the table and import the laws again.
    /// </summary>
    public const int EmbeddingDimensions = 1024;

    /// <summary>Name of the traces and metrics of the language models: which model, how long, and how many tokens.</summary>
    public const string TelemetryName = "DutchGovRag.Models";

    /// <summary>
    /// Tokens for the prompt and the answer together. Ollama silently drops the start of a longer prompt, which is
    /// where the instructions are. Five chunks of about 700 tokens and an answer fit easily,
    /// and the longest mail fits whatever characters it has.
    /// </summary>
    public const int ContextLength = 8192;

    /// <summary>On a CPU, a batch of embeddings or an answer can take minutes.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    /// <summary>After this time a new connection is made, which picks up a changed address of the server.</summary>
    private static readonly TimeSpan ConnectionLifetime = TimeSpan.FromMinutes(5);

    /// <summary>Adds the model that turns text into vectors.</summary>
    public static IServiceCollection AddEmbeddingModel(this IServiceCollection services, IConfiguration configuration, string connectionName)
    {
        var model = services.AddOllamaHttpClient(configuration, connectionName);

        // Never record the text, not even when an environment variable asks for it: a question can contain personal data.
        return services.AddSingleton(provider => new EmbeddingGeneratorBuilder<string, Embedding<float>>(CreateClient(provider, connectionName, model))
            .UseOpenTelemetry(
                sourceName: TelemetryName,
                configure: telemetry => telemetry.EnableSensitiveData = false)
            .Build());
    }

    /// <summary>Adds the model that writes answers.</summary>
    public static IServiceCollection AddChatModel(this IServiceCollection services, IConfiguration configuration, string connectionName)
    {
        var model = services.AddOllamaHttpClient(configuration, connectionName);

        return services.AddSingleton(provider => new ChatClientBuilder(CreateClient(provider, connectionName, model))
            .ConfigureOptions(options => options
                .AddOllamaOption(OllamaOption.NumCtx, ContextLength)
                // Reasoning first makes a small model much slower on a CPU, for questions that are answered by one or two articles.
                .AddOllamaOption(OllamaOption.Think, false))
            // The same rule as for the embeddings: no questions, sources or answers in the telemetry.
            .UseOpenTelemetry(
                sourceName: TelemetryName,
                configure: telemetry => telemetry.EnableSensitiveData = false)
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

        // A singleton keeps its HttpClient, so the connections are refreshed here and not by the factory.
        services.AddHttpClient(connectionName, client =>
            {
                client.BaseAddress = endpoint;
                client.Timeout = Timeout;
            })
            .UseSocketsHttpHandler((handler, _) => handler.PooledConnectionLifetime = ConnectionLifetime)
            .SetHandlerLifetime(System.Threading.Timeout.InfiniteTimeSpan);

        return (string)settings["Model"];
    }
}
