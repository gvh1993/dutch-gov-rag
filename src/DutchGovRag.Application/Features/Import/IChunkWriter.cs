namespace DutchGovRag.Application.Features.Import;

/// <summary>Stores chunks for search.</summary>
public interface IChunkWriter
{
    /// <summary>
    /// Replaces all chunks of a law or document at once, so a search never sees a mix of two versions, or a new text
    /// with the old readers. Only <paramref name="readerGroups"/> can find the chunks; nobody can when it is empty.
    /// The <paramref name="sourceFingerprint"/> identifies the text at its public source, to see later whether it has
    /// changed. It is null when there is no such source.
    /// </summary>
    Task ReplaceAsync(
        string documentId, IReadOnlyList<string> readerGroups, string? sourceFingerprint, IReadOnlyList<EmbeddedChunk> chunks,
        CancellationToken cancellationToken);
}
