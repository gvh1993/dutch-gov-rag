using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Ingestion;

/// <summary>Provides the text of laws from a public source.</summary>
public interface ILawSource
{
    /// <summary>
    /// Gets the version of a law that is in force on <paramref name="date"/>,
    /// or null when the law is unknown or not in force on that date.
    /// </summary>
    Task<Law?> GetInForceAsync(BwbId id, DateOnly date, CancellationToken cancellationToken);
}
