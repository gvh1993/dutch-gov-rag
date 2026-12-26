using System.Diagnostics.CodeAnalysis;

namespace DutchGovRag.Domain.Documents;

/// <summary>
/// A document of the organisation itself, such as a work instruction. Unlike a law, not everyone may read it, so it
/// cannot exist without saying who may (ADR 10).
/// </summary>
public sealed class InternalDocument
{
    /// <param name="id">Identifies the document, also when it is imported again.</param>
    /// <param name="title">The name used in citations.</param>
    /// <param name="source">Link to the original document.</param>
    /// <param name="readerGroups">The groups that may read it.</param>
    /// <param name="sections">The text, in reading order.</param>
    public InternalDocument(
        DocumentId id, DocumentName title, Uri source, IReadOnlyList<string> readerGroups, IReadOnlyList<DocumentSection> sections)
    {
        if (!IsSource(source))
        {
            throw new ArgumentException("A document needs an https link.", nameof(source));
        }

        if (!AreReaderGroups(readerGroups))
        {
            throw new ArgumentException("A document needs at least one group that may read it.", nameof(readerGroups));
        }

        if (sections.Count == 0)
        {
            throw new ArgumentException("A document needs at least one section.", nameof(sections));
        }

        Id = id;
        Title = title;
        Source = source;
        // Copies, so nobody can empty the lists later.
        ReaderGroups = [.. readerGroups];
        Sections = [.. sections];
    }

    public DocumentId Id { get; }

    public DocumentName Title { get; }

    public Uri Source { get; }

    public IReadOnlyList<string> ReaderGroups { get; }

    public IReadOnlyList<DocumentSection> Sections { get; }

    /// <summary>Only https: the link is shown to users, and a scheme such as <c>javascript</c> would run code.</summary>
    public static bool IsSource([NotNullWhen(true)] Uri? value) => value is { IsAbsoluteUri: true, Scheme: "https" };

    public static bool AreReaderGroups([NotNullWhen(true)] IReadOnlyList<string?>? value) =>
        value is { Count: > 0 } && !value.Any(string.IsNullOrWhiteSpace);
}
