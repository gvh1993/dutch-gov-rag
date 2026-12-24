namespace DutchGovRag.Application.Features.Mail;

/// <summary>The reply of the language model, before any check. See <see cref="MailPrompt"/> for its form.</summary>
internal sealed record MailExtraction(string? Applicant, IReadOnlyList<string?>? RequestedInformation, string? Period, string? Kind);
