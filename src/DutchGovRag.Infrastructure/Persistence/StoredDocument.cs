namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>A law or an internal document, and who may read it. A row in the table <c>documents</c>.</summary>
internal sealed class StoredDocument
{
    public required string Id { get; init; }

    /// <summary>Required, without a default: whoever adds a document has to say who may read it (ADR 10).</summary>
    public required string[] ReaderGroups { get; init; }

    /// <summary>
    /// Identifies the text at its public source, to see whether the source has changed since the import. Null for an
    /// internal document, and for a law that has no text or was imported before this column existed.
    /// </summary>
    public string? SourceFingerprint { get; init; }
}
