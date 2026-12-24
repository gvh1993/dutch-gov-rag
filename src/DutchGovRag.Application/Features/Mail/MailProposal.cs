namespace DutchGovRag.Application.Features.Mail;

/// <summary>
/// What a mail seems to say, for an employee to check. Every value is a piece of the mail itself, but the model can
/// still have picked the wrong piece, missed one, or chosen the wrong kind.
/// </summary>
public sealed record MailProposal(MailKind Kind)
{
    /// <summary>The name of the person who asks.</summary>
    public string? Applicant { get; init; }

    /// <summary>What the person wants to receive.</summary>
    public IReadOnlyList<string> RequestedInformation { get; init; } = [];

    /// <summary>The period that the information is about, in the words of the mail.</summary>
    public string? Period { get; init; }

    public IReadOnlyList<MailProblem> Problems { get; init; } = [];

    /// <summary>The language model that read the mail, when the provider reports it.</summary>
    public string? Model { get; init; }

    /// <summary>Not the data, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => $"Proposal for a mail of kind {Kind}";
}
