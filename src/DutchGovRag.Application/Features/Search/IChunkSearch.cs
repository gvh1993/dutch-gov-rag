namespace DutchGovRag.Application.Features.Search;

/// <summary>Searches the stored chunks. Implemented with pgvector; see ADR 1 for the alternatives.</summary>
public interface IChunkSearch
{
    /// <summary>
    /// Gets the chunks nearest to <paramref name="embedding"/>, the best match first. Only chunks that
    /// <paramref name="reader"/> may read take part in the search (ADR 10).
    /// </summary>
    Task<IReadOnlyList<SearchResult>> FindNearestAsync(
        ReadOnlyMemory<float> embedding, Reader reader, int limit, CancellationToken cancellationToken);
}
