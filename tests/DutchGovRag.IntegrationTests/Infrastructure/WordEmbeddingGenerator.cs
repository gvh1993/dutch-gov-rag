using Microsoft.Extensions.AI;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>
/// Counts words instead of using a model: texts that share more words are closer together. Enough to test storage and
/// ranking, without a download and with the same result on every run.
/// </summary>
internal sealed class WordEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    private const int Dimensions = 1024;

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(values.Select(Embed)));

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private static Embedding<float> Embed(string text)
    {
        var vector = new float[Dimensions];
        foreach (var word in text.ToLowerInvariant().Split([' ', '\n', ',', '.', '?'], StringSplitOptions.RemoveEmptyEntries))
        {
            // Not string.GetHashCode(): that differs per run.
            vector[word.Aggregate(17u, (hash, character) => (hash * 31) + character) % Dimensions]++;
        }

        return new Embedding<float>(vector);
    }
}
