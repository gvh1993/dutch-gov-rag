using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>Takes a mail that is not a request to record out of the list to review. The mail and the reason stay in the system.</summary>
public sealed class RejectWooRequestHandler(IWooRequestStore store, TimeProvider clock)
{
    public async Task<ReviewResult> HandleAsync(Guid id, string reason, Employee by, CancellationToken cancellationToken)
    {
        var request = await store.FindAsync(id, cancellationToken);
        if (request is null)
        {
            return new ReviewResult.NotFound();
        }

        if (request.Status != WooRequestStatus.ToReview)
        {
            return new ReviewResult.AlreadyReviewed();
        }

        request.Reject(reason, by, clock.GetUtcNow());

        return await store.TrySaveChangesAsync(cancellationToken)
            ? new ReviewResult.Done()
            : new ReviewResult.AlreadyReviewed();
    }
}
