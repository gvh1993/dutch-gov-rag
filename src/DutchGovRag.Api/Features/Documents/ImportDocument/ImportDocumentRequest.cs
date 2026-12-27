using DutchGovRag.Domain.Documents;

namespace DutchGovRag.Api.Features.Documents.ImportDocument;

/// <param name="Title">The name used in citations.</param>
/// <param name="Source">Link to the original document.</param>
/// <param name="ReaderGroups">The groups that may read the document, with the same names as in the access tokens.</param>
/// <param name="Sections">The text, in reading order.</param>
/// <param name="SkipInstructionCheck">Only for a document that was refused by mistake: someone has read the text, and it has no instruction for the AI.</param>
internal sealed record ImportDocumentRequest(
    string? Title, Uri? Source, IReadOnlyList<string?>? ReaderGroups, IReadOnlyList<ImportDocumentRequest.Section?>? Sections,
    bool SkipInstructionCheck = false)
{
    /// <summary>Explains the rules of <see cref="InternalDocument"/> per field, all at once.</summary>
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (!DocumentName.IsValid(Title))
        {
            errors["title"] = [$"Give the document a title of at most {DocumentName.MaxLength} characters."];
        }

        if (!InternalDocument.IsSource(Source))
        {
            errors["source"] = ["Use an https link to the document."];
        }

        if (!InternalDocument.AreReaderGroups(ReaderGroups))
        {
            errors["readerGroups"] = ["Name at least one group that may read the document."];
        }

        if (Sections is not { Count: > 0 }
            || Sections.Any(section => !DocumentName.IsValid(section?.Heading) || !DocumentSection.IsText(section?.Text)))
        {
            errors["sections"] = [$"Add at least one section, each with a text and a heading of at most {DocumentName.MaxLength} characters."];
        }

        return errors;
    }

    /// <summary>Only call this when <see cref="Validate"/> found no errors.</summary>
    public InternalDocument ToDocument(DocumentId id) => new(
        id,
        new DocumentName(Title!),
        Source!,
        [.. ReaderGroups!.Select(group => group!)],
        [.. Sections!.Select(section => new DocumentSection(new DocumentName(section!.Heading!), section.Text!))]);

    /// <param name="Heading">For example "2. Termijnen".</param>
    /// <param name="Text">One paragraph per line.</param>
    internal sealed record Section(string? Heading, string? Text);
}
