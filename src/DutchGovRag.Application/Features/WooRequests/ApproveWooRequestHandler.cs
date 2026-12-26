using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>Records a request with the values that the employee has checked.</summary>
public sealed class ApproveWooRequestHandler(IWooRequestStore store, TimeProvider clock)
{
    public async Task<ReviewResult> HandleAsync(Guid id, WooRequestDetails details, Employee by, CancellationToken cancellationToken) =>
        await store.ReviewAsync(
            id,
            request =>
            {
                if (request.Status != WooRequestStatus.ToReview)
                {
                    return new ReviewResult.AlreadyReviewed();
                }

                request.Approve(details, by, clock.GetUtcNow());

                return new ReviewResult.Done();
            },
            cancellationToken) ?? new ReviewResult.NotFound();
}
