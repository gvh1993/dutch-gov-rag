using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Search;

/// <summary>Finds the chunks whose meaning is closest to a question.</summary>
public sealed class SearchLawsHandler(
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IChunkSearch chunkSearch)
{
    public async Task<IReadOnlyList<SearchResult>> HandleAsync(string question, int limit, CancellationToken cancellationToken)
    {
        var embedding = await embeddingGenerator.GenerateVectorAsync(question, cancellationToken: cancellationToken);

        return await chunkSearch.FindNearestAsync(embedding, limit, cancellationToken);
    }
}
