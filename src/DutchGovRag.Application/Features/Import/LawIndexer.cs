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
    public async Task<IndexedLaw> IndexAsync(LawSourceResult.Found found, CancellationToken cancellationToken)
    {
        var chunks = DocumentChunker.Split(found.Law);
        var questionCount = await indexer.IndexAsync(found.Law.Id.Value, [Reader.Everyone], found.Fingerprint, chunks, cancellationToken);

        return new IndexedLaw(chunks.Count, questionCount);
    }

    /// <summary>
    /// Removes the text of a law, so it is no longer used for answers. The law itself stays known, so a refresh finds it
    /// again when it comes back into force.
    /// </summary>
    public Task ClearAsync(BwbId id, CancellationToken cancellationToken) =>
        indexer.IndexAsync(id.Value, [Reader.Everyone], sourceFingerprint: null, [], cancellationToken);
}

/// <param name="ChunkCount">Number of chunks that the law was split into.</param>
/// <param name="QuestionCount">Number of questions that a model wrote; 0 unless <see cref="ImportOptions.WriteQuestions"/> is on.</param>
public sealed record IndexedLaw(int ChunkCount, int QuestionCount);
