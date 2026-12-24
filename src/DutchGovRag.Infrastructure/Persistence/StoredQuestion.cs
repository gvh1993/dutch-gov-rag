using Pgvector;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>A question that a model wrote to find a chunk by; never shown. A row in the table <c>chunk_questions</c>.</summary>
internal sealed class StoredQuestion
{
    /// <summary>Chosen by the database.</summary>
    public long Id { get; init; }

    public long ChunkId { get; init; }

    public required string Text { get; init; }

    public required Vector Embedding { get; init; }
}
