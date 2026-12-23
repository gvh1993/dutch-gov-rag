using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Documents;

namespace DutchGovRag.Api.Features.Documents.ImportDocument;

/// <param name="Title">The name used in citations.</param>
/// <param name="Source">Link to the original document.</param>
/// <param name="ReaderGroups">The groups that may read the document, with the same names as in the access tokens.</param>
/// <param name="Sections">The text, in reading order.</param>
internal sealed record ImportDocumentRequest(
    string? Title, Uri? Source, IReadOnlyList<string?>? ReaderGroups, IReadOnlyList<ImportDocumentRequest.Section?>? Sections)
{
    /// <summary>For the title and for each heading. They are repeated in every chunk.</summary>
    private const int MaxNameLength = 200;

    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (!IsName(Title))
        {
            errors["title"] = [$"Give the document a title of at most {MaxNameLength} characters."];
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
            || Sections.Any(section => !IsName(section?.Heading) || string.IsNullOrWhiteSpace(section?.Text)))
        {
            errors["sections"] = [$"Add at least one section, each with a text and a heading of at most {MaxNameLength} characters."];
        }
        else if (Sections.SelectMany(section => Paragraphs(section!)).Any(paragraph => paragraph.Length > DocumentChunker.MaxTextLength))
        {
            // A paragraph is never split, and a very long one would push the instructions out of the prompt.
            errors["sections"] = [$"Use at most {DocumentChunker.MaxTextLength} characters per paragraph. A new line starts a new paragraph."];
        }

        return errors;
    }

    /// <summary>Only call this when <see cref="Validate"/> found no errors.</summary>
    public InternalDocument ToDocument(DocumentId id) => new(
        id,
        Title!,
        Source!,
        [.. ReaderGroups!.Select(group => group!)],
        [.. Sections!.Select(section => new DocumentSection(section!.Heading!, Paragraphs(section)))]);

    private static bool IsName(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= MaxNameLength;

    private static string[] Paragraphs(Section section) =>
        section.Text!.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <param name="Heading">For example "2. Termijnen".</param>
    /// <param name="Text">One paragraph per line.</param>
    internal sealed record Section(string? Heading, string? Text);
}
