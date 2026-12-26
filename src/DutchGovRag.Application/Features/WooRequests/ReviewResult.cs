namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>What came out of approving or rejecting a request.</summary>
public abstract record ReviewResult
{
    private ReviewResult()
    {
    }

    public sealed record Done : ReviewResult;

    /// <summary>Someone was earlier. Nothing changed.</summary>
    public sealed record AlreadyReviewed : ReviewResult;

    public sealed record NotFound : ReviewResult;
}
