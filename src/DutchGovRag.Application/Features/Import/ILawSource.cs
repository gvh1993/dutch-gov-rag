using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Provides the text of laws from a public source.</summary>
public interface ILawSource
{
    /// <summary>
    /// Gets the version of a law that is in force on <paramref name="date"/>. When its text is still the one with
    /// <paramref name="knownFingerprint"/>, the answer is <see cref="LawSourceResult.Unchanged"/>, without the text.
    /// </summary>
    Task<LawSourceResult> GetInForceAsync(BwbId id, DateOnly date, string? knownFingerprint, CancellationToken cancellationToken);
}
