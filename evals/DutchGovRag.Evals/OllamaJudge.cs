using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;

namespace DutchGovRag.Evals;

/// <summary>Creates the client for the judge. To use another provider, return another <see cref="IChatClient"/>.</summary>
internal static class OllamaJudge
{
    /// <summary>Tokens for the prompt and the verdict together. Ollama silently drops the start of a longer prompt.</summary>
    private const int ContextLength = 4096;

    public static IChatClient CreateClient(Uri endpoint, string model)
    {
        // On a CPU, one verdict can take minutes when the model must be loaded first.
        var httpClient = new HttpClient { BaseAddress = endpoint, Timeout = TimeSpan.FromMinutes(10) };

        return new ChatClientBuilder(new OllamaApiClient(httpClient, model))
            .ConfigureOptions(options => options
                .AddOllamaOption(OllamaOption.NumCtx, ContextLength)
                // The verdict already contains a reason. Hidden reasoning as well makes a run take hours on a CPU.
                .AddOllamaOption(OllamaOption.Think, false))
            .Build();
    }
}
