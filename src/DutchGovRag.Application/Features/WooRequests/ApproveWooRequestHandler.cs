using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>Records a request with the values that the employee has checked.</summary>
public sealed class ApproveWooRequestHandler(IWooRequestStore store, TimeProvider clock)
{
    public async Task<ReviewResult> HandleAsync(Guid id, WooRequestDetails details, Employee by, CancellationToken cancellationToken)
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

        request.Approve(details, by, clock.GetUtcNow());

        return await store.TrySaveChangesAsync(cancellationToken)
            ? new ReviewResult.Done()
            : new ReviewResult.AlreadyReviewed();
    }
}
