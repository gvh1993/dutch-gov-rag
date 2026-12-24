using DutchGovRag.Domain.Mail;

namespace DutchGovRag.Api.Features.Mail.ReadMail;

/// <param name="Sender">As in the header of the mail, for example "Jan Jansen &lt;jan@example.com&gt;".</param>
/// <param name="Subject">Can be left out.</param>
/// <param name="Body">The text, without markup or attachments.</param>
internal sealed record ReadMailRequest(string? Sender, string? Subject, string? Body)
{
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();
        if (!IncomingMail.IsSender(Sender))
        {
            errors["sender"] = [$"Give the sender, in at most {IncomingMail.MaxSenderBytes} bytes of UTF-8."];
        }

        if (!IncomingMail.IsSubject(Subject ?? ""))
        {
            errors["subject"] = [$"Use a subject of at most {IncomingMail.MaxSubjectBytes} bytes of UTF-8."];
        }

        if (!IncomingMail.IsBody(Body))
        {
            errors["body"] = [$"Give the text of the mail, in at most {IncomingMail.MaxBodyBytes} bytes of UTF-8."];
        }

        return errors;
    }

    /// <summary>Only call this when <see cref="Validate"/> found no errors.</summary>
    public IncomingMail ToMail() => new(Sender!, Subject ?? "", Body!);

    /// <summary>Not the text, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => nameof(ReadMailRequest);
}
