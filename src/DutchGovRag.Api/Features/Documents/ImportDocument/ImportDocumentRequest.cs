using DutchGovRag.Domain.Documents;

namespace DutchGovRag.Api.Features.Documents.ImportDocument;

/// <param name="Title">The name used in citations.</param>
/// <param name="Source">Link to the original document.</param>
/// <param name="ReaderGroups">The groups that may read the document, with the same names as in the access tokens.</param>
/// <param name="Sections">The text, in reading order.</param>
internal sealed record ImportDocumentRequest(
    string? Title, Uri? Source, IReadOnlyList<string?>? ReaderGroups, IReadOnlyList<ImportDocumentRequest.Section?>? Sections)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(Title))
        {
            errors["title"] = ["Give the document a title."];
        }

        if (Source is not { IsAbsoluteUri: true, Scheme: "https" })
        {
            errors["source"] = ["Use an https link to the document."];
        }

        if (ReaderGroups is not { Count: > 0 } || ReaderGroups.Any(string.IsNullOrWhiteSpace))
        {
            errors["readerGroups"] = ["Name at least one group that may read the document."];
        }

        if (Sections is not { Count: > 0 }
            || Sections.Any(section => string.IsNullOrWhiteSpace(section?.Heading) || string.IsNullOrWhiteSpace(section.Text)))
        {
            errors["sections"] = ["Add at least one section, each with a heading and a text."];
        }

        return errors;
    }

    /// <summary>Only call this when <see cref="Validate"/> found no errors.</summary>
    public InternalDocument ToDocument(DocumentId id) => new(
        id,
        Title!,
        Source!,
        [.. ReaderGroups!.Select(group => group!)],
        [.. Sections!.Select(section => new DocumentSection(
            section!.Heading!,
            section.Text!.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))]);

    /// <param name="Heading">For example "2. Termijnen".</param>
    /// <param name="Text">One paragraph per line.</param>
    internal sealed record Section(string? Heading, string? Text);
}
