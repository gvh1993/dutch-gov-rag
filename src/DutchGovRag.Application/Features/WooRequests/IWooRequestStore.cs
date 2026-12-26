using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>Keeps the requests with their logs.</summary>
public interface IWooRequestStore
{
    Task AddAsync(WooRequest request, CancellationToken cancellationToken);

    Task<WooRequest?> FindAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every request: first what has to be reviewed, then approved, then rejected, each with the oldest first.</summary>
    Task<IReadOnlyList<WooRequestSummary>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Runs <paramref name="review"/> on the stored request and saves the result. When someone else changed the request in
    /// the meantime, it runs again on the new state, so it has to look at the status itself. Returns null when there is no
    /// such request.
    /// </summary>
    Task<ReviewResult?> ReviewAsync(Guid id, Func<WooRequest, ReviewResult> review, CancellationToken cancellationToken);
}
