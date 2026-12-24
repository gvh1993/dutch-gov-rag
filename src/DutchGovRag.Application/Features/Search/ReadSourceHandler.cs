using DutchGovRag.Application.Features.Import;

namespace DutchGovRag.Application.Features.Search;

/// <summary>Gets a whole article or section by its citation, when the reader may see it.</summary>
public sealed class ReadSourceHandler(IChunkSearch chunkSearch)
{
    /// <returns>The chunks of the article or section, in the order of the text. Empty when there is none that the reader may see.</returns>
    public Task<IReadOnlyList<DocumentChunk>> HandleAsync(string citation, Reader reader, CancellationToken cancellationToken) =>
        chunkSearch.FindByCitationAsync(citation, reader, cancellationToken);
}
