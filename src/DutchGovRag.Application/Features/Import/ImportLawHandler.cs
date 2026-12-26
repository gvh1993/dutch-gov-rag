using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Makes a law searchable: reads the version in force, splits it, and stores the chunks with their embeddings.</summary>
public sealed class ImportLawHandler(LawIndexer indexer)
{
    /// <summary>Imports a law. A previous import of the same law is replaced, also when the text is still the same.</summary>
    public async Task<ImportLawResult> HandleAsync(BwbId id, CancellationToken cancellationToken)
    {
        if (await indexer.ReadAsync(id, knownFingerprint: null, cancellationToken) is not LawSourceResult.Found found)
        {
            return new ImportLawResult.NotFound();
        }

        var indexed = await indexer.IndexAsync(found, cancellationToken);

        return new ImportLawResult.Imported(
            found.Law.Title, found.Law.ValidFrom, found.Law.Articles.Count, indexed.ChunkCount, indexed.QuestionCount);
    }
}
