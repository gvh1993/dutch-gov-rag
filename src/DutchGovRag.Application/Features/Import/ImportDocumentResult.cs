namespace DutchGovRag.Application.Features.Import;

/// <summary>What came out of the import of an internal document. Every host decides how to show it.</summary>
public abstract record ImportDocumentResult
{
    private ImportDocumentResult()
    {
    }

    public sealed record Imported(int ChunkCount) : ImportDocumentResult;

    /// <summary>A paragraph is longer than <see cref="DocumentChunker.MaxTextLength"/>. Nothing was imported.</summary>
    public sealed record ParagraphTooLong : ImportDocumentResult;

    /// <summary>The text seems to have an instruction for the AI in it. Nothing was imported.</summary>
    /// <param name="Citations">Every section to read, for example "Werkinstructie bezwaar, 2. Termijnen".</param>
    public sealed record HiddenInstruction(IReadOnlyList<string> Citations) : ImportDocumentResult;

    /// <summary>The model is still busy with something else for this user. Nothing was imported.</summary>
    public sealed record Busy : ImportDocumentResult;
}
