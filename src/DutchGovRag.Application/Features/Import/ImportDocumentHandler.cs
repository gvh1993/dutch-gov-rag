using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Models;
using DutchGovRag.Domain.Documents;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Makes an internal document searchable for the groups that may read it.</summary>
public sealed class ImportDocumentHandler(ChunkIndexer indexer, HiddenInstructionDetector detector, ModelLimiter limiter)
{
    /// <summary>Imports a document. A previous import with the same id is replaced, including who may read it.</summary>
    /// <param name="document">The document to import.</param>
    /// <param name="skipInstructionCheck">True when a person has read the text, for a document that was refused by mistake.</param>
    /// <param name="userId">Who imports it, because the language model has a limit per user.</param>
    /// <param name="cancellationToken">Stops the import.</param>
    public async Task<ImportDocumentResult> HandleAsync(
        InternalDocument document, bool skipInstructionCheck, string userId, CancellationToken cancellationToken)
    {
        // A paragraph is never split, and a very long one would push the instructions out of the prompt.
        if (document.Sections.SelectMany(section => section.Paragraphs).Any(paragraph => paragraph.Length > DocumentChunker.MaxTextLength))
        {
            return new ImportDocumentResult.ParagraphTooLong();
        }

        var chunks = DocumentChunker.Split(document);

        if (!skipInstructionCheck)
        {
            using var lease = limiter.Acquire(userId);
            if (!lease.IsAcquired)
            {
                return new ImportDocumentResult.Busy();
            }

            // All of them, and not only the first: whoever skips the check has to know every place to read.
            var suspicious = new List<string>();
            foreach (var (citation, text) in GetTextsForModel(chunks))
            {
                if (await detector.ContainsInstructionAsync(text, cancellationToken))
                {
                    suspicious.Add(citation);
                }
            }

            if (suspicious.Count > 0)
            {
                return new ImportDocumentResult.HiddenInstruction([.. suspicious.Distinct()]);
            }
        }

        await indexer.IndexAsync(document.Id.Value, document.ReaderGroups, sourceFingerprint: null, chunks, cancellationToken);

        return new ImportDocumentResult.Imported(chunks.Count);
    }

    /// <summary>
    /// Gets every text that the model can get to read: the parts, and also the whole section when it fits in a prompt.
    /// Otherwise an instruction could hide in the place where a section is split.
    /// </summary>
    private static IEnumerable<(string Citation, string Text)> GetTextsForModel(IReadOnlyList<DocumentChunk> chunks) =>
        chunks.Select(chunk => (chunk.Citation, chunk.Text))
            .Concat(chunks
                .Where(chunk => chunk.ArticleText.Length <= SourceCollector.MaxLength)
                .Select(chunk => (chunk.Citation, chunk.ArticleText)))
            .Distinct();
}
