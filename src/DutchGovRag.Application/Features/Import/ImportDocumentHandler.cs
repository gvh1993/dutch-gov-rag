using DutchGovRag.Domain.Documents;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Makes an internal document searchable for the groups that may read it.</summary>
public sealed class ImportDocumentHandler(ChunkIndexer indexer)
{
    /// <summary>Imports a document. A previous import with the same id is replaced, including who may read it.</summary>
    public async Task<ImportDocumentResult> HandleAsync(InternalDocument document, CancellationToken cancellationToken)
    {
        // A paragraph is never split, and a very long one would push the instructions out of the prompt.
        if (document.Sections.SelectMany(section => section.Paragraphs).Any(paragraph => paragraph.Length > DocumentChunker.MaxTextLength))
        {
            return new ImportDocumentResult.ParagraphTooLong();
        }

        var chunks = DocumentChunker.Split(document);
        await indexer.IndexAsync(document.Id.Value, document.ReaderGroups, sourceFingerprint: null, chunks, cancellationToken);

        return new ImportDocumentResult.Imported(chunks.Count);
    }
}
