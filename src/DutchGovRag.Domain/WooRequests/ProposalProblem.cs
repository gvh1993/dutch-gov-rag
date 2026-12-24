namespace DutchGovRag.Domain.WooRequests;

/// <summary>Something that an employee has to look at before the request can be recorded.</summary>
public sealed record ProposalProblem(ProposalField Field, ProblemReason Reason);

public enum ProposalField
{
    Applicant,
    RequestedInformation,
    Period,
}

public enum ProblemReason
{
    /// <summary>A request needs this, and it was not found.</summary>
    Missing,

    /// <summary>A value was suggested that is not in the mail. That value is left out.</summary>
    NotInMail,

    /// <summary>The mail may ask for more than is proposed, because the maximum number of items was reached.</summary>
    TooMany,
}
