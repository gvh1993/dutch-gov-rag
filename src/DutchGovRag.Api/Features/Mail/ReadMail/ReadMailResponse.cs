using System.Text.Json.Serialization;
using DutchGovRag.Application.Features.Mail;

namespace DutchGovRag.Api.Features.Mail.ReadMail;

/// <param name="Kind">What the mail seems to be. The other fields are only filled for a Woo request.</param>
/// <param name="Applicant">The name of the person who asks, or null when it was not found.</param>
/// <param name="RequestedInformation">What the person wants to receive, in the words of the mail.</param>
/// <param name="Period">The period that the information is about, in the words of the mail.</param>
/// <param name="Problems">What an employee has to look at.</param>
/// <param name="Model">The language model that read the mail.</param>
internal sealed record ReadMailResponse(
    [property: JsonConverter(typeof(JsonStringEnumConverter<MailKind>))] MailKind Kind,
    string? Applicant,
    IReadOnlyList<string> RequestedInformation,
    string? Period,
    IReadOnlyList<ReadMailResponse.Problem> Problems,
    string? Model)
{
    public static ReadMailResponse From(MailProposal proposal) => new(
        proposal.Kind,
        proposal.Applicant,
        proposal.RequestedInformation,
        proposal.Period,
        [.. proposal.Problems.Select(problem => new Problem(problem.Field, problem.Reason))],
        proposal.Model);

    /// <summary>Not the data, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => nameof(ReadMailResponse);

    internal sealed record Problem(
        [property: JsonConverter(typeof(JsonStringEnumConverter<MailField>))] MailField Field,
        [property: JsonConverter(typeof(JsonStringEnumConverter<MailProblemReason>))] MailProblemReason Reason);
}
