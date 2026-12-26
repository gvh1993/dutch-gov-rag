using Microsoft.Extensions.Options;

namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>Deletes the requests that were reviewed too long ago to keep, with their mails and logs.</summary>
public sealed class DeleteOldWooRequestsHandler(IWooRequestStore store, IOptions<WooRequestRetention> retention, TimeProvider clock)
{
    /// <summary>Returns how many requests were deleted.</summary>
    public Task<int> HandleAsync(CancellationToken cancellationToken)
    {
        var oldestReviewToKeep = clock.GetUtcNow().AddDays(-retention.Value.DaysAfterReview);

        return store.DeleteReviewedBeforeAsync(oldestReviewToKeep, cancellationToken);
    }
}
