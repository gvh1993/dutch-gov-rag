using DutchGovRag.Application.Features.Search;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Makes a law searchable: reads the version in force, splits it, and stores the chunks with their embeddings.</summary>
public sealed class ImportLawHandler(
    ILawSource lawSource,
    ChunkIndexer indexer,
    TimeProvider timeProvider)
{
    private static readonly TimeZoneInfo DutchTime = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    /// <summary>Imports a law. A previous import of the same law is replaced.</summary>
    /// <returns>What was imported, or null when the law is unknown or not in force today.</returns>
    public async Task<ImportedLaw?> HandleAsync(BwbId id, CancellationToken cancellationToken)
    {
        // Laws take effect at midnight in the Netherlands, not in UTC.
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), DutchTime).DateTime);

        var law = await lawSource.GetInForceAsync(id, today, cancellationToken);
        if (law is null)
        {
            return null;
        }

        var chunks = DocumentChunker.Split(law);
        var questionCount = await indexer.IndexAsync(law.Id.Value, [Reader.Everyone], chunks, cancellationToken);

        return new ImportedLaw(law.Title, law.ValidFrom, law.Articles.Count, chunks.Count, questionCount);
    }
}
