namespace DutchGovRag.Domain.WooRequests;

public enum WooRequestStatus
{
    /// <summary>The values are only a proposal.</summary>
    ToReview,

    /// <summary>An employee has checked the values.</summary>
    Approved,

    /// <summary>An employee decided that the mail should not be recorded as a request.</summary>
    Rejected,
}
