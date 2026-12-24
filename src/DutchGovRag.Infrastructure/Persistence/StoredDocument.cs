namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>A law or an internal document, and who may read it. A row in the table <c>documents</c>.</summary>
internal sealed class StoredDocument
{
    public required string Id { get; init; }

    /// <summary>Required, without a default: whoever adds a document has to say who may read it (ADR 10).</summary>
    public required string[] ReaderGroups { get; init; }
}
