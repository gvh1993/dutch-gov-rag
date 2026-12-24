using DutchGovRag.Domain.Questions;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Search;

/// <summary>Finds the chunks whose meaning is closest to a question, among those that the reader may see.</summary>
public sealed class SearchLawsHandler(
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IChunkSearch chunkSearch)
{
    /// <summary>Most chunks in one search.</summary>
    public const int MaxLimit = 20;

    public async Task<IReadOnlyList<SearchResult>> HandleAsync(Question question, Reader reader, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaxLimit);

        var embedding = await embeddingGenerator.GenerateVectorAsync(question.Value, cancellationToken: cancellationToken);

        return await chunkSearch.FindNearestAsync(embedding, reader, limit, cancellationToken);
    }
}
