using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Search;

/// <summary>Finds the chunks whose meaning is closest to a question, among those that the reader may see.</summary>
public sealed class SearchLawsHandler(
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IChunkSearch chunkSearch)
{
    /// <summary>Longest question that a host may accept, in characters.</summary>
    public const int MaxQuestionLength = 1000;

    /// <summary>Most chunks that a host may ask for.</summary>
    public const int MaxLimit = 20;

    public async Task<IReadOnlyList<SearchResult>> HandleAsync(string question, Reader reader, int limit, CancellationToken cancellationToken)
    {
        var embedding = await embeddingGenerator.GenerateVectorAsync(question, cancellationToken: cancellationToken);

        return await chunkSearch.FindNearestAsync(embedding, reader, limit, cancellationToken);
    }
}
