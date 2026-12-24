namespace DutchGovRag.Application.Features.Mail;

/// <summary>The reply of the language model, before any check. See <see cref="MailPrompt"/> for its form.</summary>
internal sealed record MailExtraction(string? Applicant, IReadOnlyList<string?>? RequestedInformation, string? Period, string? Kind)
{
    /// <summary>Not the data, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => nameof(MailExtraction);
}
