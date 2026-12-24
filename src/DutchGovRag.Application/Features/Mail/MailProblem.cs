namespace DutchGovRag.Application.Features.Mail;

/// <summary>Something that an employee has to look at before the request can be recorded.</summary>
public sealed record MailProblem(MailField Field, MailProblemReason Reason);

public enum MailProblemReason
{
    /// <summary>A request needs this, and the model did not find it.</summary>
    Missing,

    /// <summary>The model gave a value that is not in the mail. That value is left out.</summary>
    NotInMail,

    /// <summary>The mail asks for more than is proposed. The rest is left out.</summary>
    TooMany,
}
