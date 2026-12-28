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

    /// <summary>All parts of the article or section together, for the language model. Search only uses <see cref="Text"/>.</summary>
    public required string ArticleText { get; init; }

    public required string Source { get; init; }

    public required Vector Embedding { get; init; }

    /// <summary>Empty until the model has written them; see <see cref="StoredSearchQuestion"/>.</summary>
    public List<StoredSearchQuestion> Questions { get; init; } = [];
}
