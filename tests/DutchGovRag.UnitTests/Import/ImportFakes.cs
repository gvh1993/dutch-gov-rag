using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using Microsoft.Extensions.AI;

namespace DutchGovRag.UnitTests.Import;

/// <summary>The "embedding" of a chunk is the number at its end.</summary>
internal sealed class NumberEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(
            values.Select(value => new Embedding<float>(new[] { float.Parse(value.Split('\n')[^1]) }))));

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

internal sealed class RecordingWriter : IChunkWriter
{
    public List<Replacement> Replacements { get; } = [];

    public Task ReplaceAsync(
        string documentId, IReadOnlyList<string> readerGroups, string? sourceFingerprint, IReadOnlyList<EmbeddedChunk> chunks,
        CancellationToken cancellationToken)
    {
        Replacements.Add(new Replacement(documentId, sourceFingerprint, chunks));

        return Task.CompletedTask;
    }

    internal sealed record Replacement(string DocumentId, string? Fingerprint, IReadOnlyList<EmbeddedChunk> Chunks);
}

internal static class TestLaw
{
    public static Law Create(BwbId id, DateOnly validFrom, int articleCount = 1) => new(id, "Testwet", validFrom,
        [.. Enumerable.Range(1, articleCount).Select(number =>
            new Article($"Artikel {number}", null, [], [$"{number}"], new Uri("https://wetten.overheid.nl")))]);
}
