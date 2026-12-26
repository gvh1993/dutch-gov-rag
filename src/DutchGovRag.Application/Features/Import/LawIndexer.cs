using DutchGovRag.Application.Features.Search;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Reads the version of a law that is in force today, and makes it searchable for everyone.</summary>
public sealed class LawIndexer(ILawSource lawSource, ChunkIndexer indexer, TimeProvider timeProvider)
{
    private static readonly TimeZoneInfo DutchTime = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    public Task<LawSourceResult> ReadAsync(BwbId id, string? knownFingerprint, CancellationToken cancellationToken)
    {
        // Laws take effect at midnight in the Netherlands, not in UTC.
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), DutchTime).DateTime);

        return lawSource.GetInForceAsync(id, today, knownFingerprint, cancellationToken);
    }

    /// <summary>Replaces the text of the law.</summary>
    /// <returns>The number of chunks.</returns>
    public async Task<int> IndexAsync(LawSourceResult.Found found, CancellationToken cancellationToken)
    {
        var chunks = DocumentChunker.Split(found.Law);
        await indexer.IndexAsync(found.Law.Id.Value, [Reader.Everyone], found.Fingerprint, chunks, cancellationToken);

        return chunks.Count;
    }

    /// <summary>
    /// Removes the text of a law, so it is no longer used for answers. The law itself stays known, so a refresh finds it
    /// again when it comes back into force.
    /// </summary>
    public Task ClearAsync(BwbId id, CancellationToken cancellationToken) =>
        indexer.IndexAsync(id.Value, [Reader.Everyone], sourceFingerprint: null, [], cancellationToken);
}
