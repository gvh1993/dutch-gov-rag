using Pgvector;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>A piece of a document with its citation and embedding. A row in the table <c>chunks</c>.</summary>
internal sealed class StoredChunk
{
    /// <summary>Chosen by the database. Follows the order of the text within a document.</summary>
    public long Id { get; init; }

    public required string DocumentId { get; init; }

    public StoredDocument? Document { get; init; }

    public required string Citation { get; init; }

    public required string Text { get; init; }

    public required string Source { get; init; }

    public required Vector Embedding { get; init; }

    /// <summary>Empty unless the import writes questions.</summary>
    public List<StoredQuestion> Questions { get; init; } = [];
}
