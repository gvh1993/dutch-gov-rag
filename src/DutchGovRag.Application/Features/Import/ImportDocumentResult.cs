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
}
