namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>How long requests are kept, under <c>WooRequestRetention</c> in the settings. The organisation decides this.</summary>
public sealed class WooRequestRetention
{
    /// <summary>Counted from the review. A request that is not reviewed yet is always kept.</summary>
    public int DaysAfterReview { get; init; } = 365;
}
