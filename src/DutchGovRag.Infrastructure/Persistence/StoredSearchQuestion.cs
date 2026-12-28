using Pgvector;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>A question in plain language that a chunk answers, written by a model. A row in the table <c>search_questions</c>.</summary>
internal sealed class StoredSearchQuestion
{
    /// <summary>Chosen by the database.</summary>
    public long Id { get; init; }

    public long ChunkId { get; init; }

    /// <summary>Not used by search. It is here to see what the model wrote when search finds the wrong text.</summary>
    public required string Text { get; init; }

    public required Vector Embedding { get; init; }
}
