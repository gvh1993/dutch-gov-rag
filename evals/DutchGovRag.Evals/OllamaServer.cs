using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;

namespace DutchGovRag.Evals;

/// <summary>The server with the judge. To use another provider for the judge, return another <see cref="IChatClient"/>.</summary>
internal sealed class OllamaServer(Uri endpoint) : IDisposable
{
    /// <summary>Tokens for the prompt and the verdict together. Enough for the articles behind a sentence. Ollama silently drops the start of a longer prompt.</summary>
    private const int ContextLength = 8192;

    // Loading a large model can take minutes, and so can one verdict on a CPU.
    private readonly HttpClient _httpClient = new() { BaseAddress = endpoint, Timeout = TimeSpan.FromMinutes(10) };

    /// <summary>Creates the client for the judge, and downloads the model first when it is not there yet.</summary>
    public async Task<IChatClient> CreateJudgeAsync(string model, CancellationToken cancellationToken)
    {
        // The caller owns the HttpClient, so disposing this client does not close it.
        var client = new OllamaApiClient(_httpClient, model);
        if (!(await client.ListLocalModelsAsync(cancellationToken)).Any(local => local.Name == model))
        {
            Console.WriteLine($"Downloading {model}...");
            await foreach (var _ in client.PullModelAsync(new PullModelRequest { Model = model }, cancellationToken))
            {
                // Ollama reports progress; the download is complete when the stream ends.
            }
        }

        return new ChatClientBuilder(client)
            .ConfigureOptions(options => options
                .AddOllamaOption(OllamaOption.NumCtx, ContextLength)
                // The verdict already contains a reason. Hidden reasoning as well makes a run take hours on a CPU.
                .AddOllamaOption(OllamaOption.Think, false))
            .Build();
    }

    public void Dispose() => _httpClient.Dispose();
}
