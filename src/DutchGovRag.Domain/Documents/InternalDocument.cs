namespace DutchGovRag.Domain.Documents;

/// <summary>A document of the organisation itself, such as a work instruction. Unlike a law, not everyone may read it.</summary>
/// <param name="Id">Identifies the document, also when it is imported again.</param>
/// <param name="Title">The name used in citations.</param>
/// <param name="Source">Link to the original document.</param>
/// <param name="ReaderGroups">The groups that may read it. Without groups nobody can find it.</param>
/// <param name="Sections">The text, in reading order.</param>
public sealed record InternalDocument(
    DocumentId Id,
    string Title,
    Uri Source,
    IReadOnlyList<string> ReaderGroups,
    IReadOnlyList<DocumentSection> Sections);
