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
    /// Saves what changed in the request that <see cref="FindAsync"/> returned. Returns false, and saves nothing, when
    /// someone else changed that request in the meantime.
    /// </summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Deletes every request that was approved or rejected before this moment, with its mail and log. Returns how many.
    /// </summary>
    Task<int> DeleteReviewedBeforeAsync(DateTimeOffset moment, CancellationToken cancellationToken);
}
