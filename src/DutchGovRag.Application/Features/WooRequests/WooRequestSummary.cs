using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>A request in a list.</summary>
/// <param name="Id">To open the request.</param>
/// <param name="Applicant">Null as long as nobody knows it.</param>
/// <param name="Subject">The subject of the mail, which can be empty.</param>
/// <param name="ReceivedOn">The day on which the mail came in.</param>
/// <param name="Status">Whether an employee has reviewed it.</param>
public sealed record WooRequestSummary(Guid Id, string? Applicant, string Subject, DateOnly ReceivedOn, WooRequestStatus Status)
{
    public DecisionDeadline Deadline => DecisionDeadline.ForRequestReceivedOn(ReceivedOn);

    /// <summary>Not the data, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => $"Request {Id}, {Status}";
}
