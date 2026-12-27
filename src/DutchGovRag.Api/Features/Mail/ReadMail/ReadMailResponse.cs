using System.Text.Json.Serialization;
using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Api.Features.Mail.ReadMail;

/// <param name="Kind">What the mail seems to be. The other fields are only filled for a Woo request.</param>
/// <param name="Applicant">The name of the person who asks, or null when it was not found.</param>
/// <param name="RequestedInformation">What the person wants to receive, in the words of the mail.</param>
/// <param name="Period">The period that the information is about, in the words of the mail.</param>
/// <param name="Problems">What an employee has to look at.</param>
/// <param name="Model">The language model that read the mail.</param>
internal sealed record ReadMailResponse(
    [property: JsonConverter(typeof(JsonStringEnumConverter<ReadMailResponse.MailKind>))] ReadMailResponse.MailKind Kind,
    string? Applicant,
    IReadOnlyList<string> RequestedInformation,
    string? Period,
    IReadOnlyList<ReadMailResponse.Problem> Problems,
    string? Model)
{
    internal enum MailKind
    {
        Other,
        WooRequest,

        /// <summary>The mail seems to have an instruction for the AI in it, so an employee has to read it.</summary>
        HiddenInstruction,
    }

    public static ReadMailResponse From(WooRequestProposal proposal, string? model) => new(
        MailKind.WooRequest,
        proposal.Applicant?.Text,
        [.. proposal.RequestedInformation.Select(quote => quote.Text)],
        proposal.Period?.Text,
        [.. proposal.Problems.Select(problem => new Problem(problem.Field, problem.Reason))],
        model);

    public static ReadMailResponse ForOtherMail(string? model) => new(MailKind.Other, null, [], null, [], model);

    public static ReadMailResponse ForHiddenInstruction() => new(MailKind.HiddenInstruction, null, [], null, [], null);

    /// <summary>Not the data, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => nameof(ReadMailResponse);

    internal sealed record Problem(
        [property: JsonConverter(typeof(JsonStringEnumConverter<ProposalField>))] ProposalField Field,
        [property: JsonConverter(typeof(JsonStringEnumConverter<ProblemReason>))] ProblemReason Reason);
}
