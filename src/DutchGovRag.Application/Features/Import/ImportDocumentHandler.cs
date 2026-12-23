using DutchGovRag.Domain.Documents;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Makes an internal document searchable for the groups that may read it.</summary>
public sealed class ImportDocumentHandler(ChunkIndexer indexer)
{
    /// <summary>Imports a document. A previous import with the same id is replaced, including who may read it.</summary>
    /// <returns>The number of chunks.</returns>
    public async Task<int> HandleAsync(InternalDocument document, CancellationToken cancellationToken)
    {
        var chunks = DocumentChunker.Split(document);
        await indexer.IndexAsync(document.Id.Value, document.ReaderGroups, chunks, cancellationToken);

        return chunks.Count;
    }
}
