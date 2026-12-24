using System.Diagnostics.CodeAnalysis;

namespace DutchGovRag.Domain.Mail;

/// <summary>An e-mail that someone sent to the organisation. Everything in it was written by an outsider.</summary>
public sealed record IncomingMail
{
    /// <summary>In characters. An address has at most 254; this leaves room for a name.</summary>
    public const int MaxSenderLength = 320;

    /// <summary>In characters.</summary>
    public const int MaxSubjectLength = 500;

    /// <summary>In characters. About four pages, which leaves room for the instructions and the reply of the language model.</summary>
    public const int MaxBodyLength = 8000;

    public IncomingMail(string sender, string subject, string body)
    {
        if (!IsSender(sender) || !IsSubject(subject) || !IsBody(body))
        {
            // Without the text itself: a mail contains personal data, and exceptions end up in logs (ADR 8).
            throw new ArgumentException("A mail needs a sender and a text, and no part may be too long.");
        }

        Sender = sender;
        Subject = subject;
        Body = body;
    }

    /// <summary>As in the header of the mail, for example "Jan Jansen &lt;jan@example.com&gt;".</summary>
    public string Sender { get; }

    /// <summary>Can be empty.</summary>
    public string Subject { get; }

    public string Body { get; }

    public static bool IsSender([NotNullWhen(true)] string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= MaxSenderLength;

    public static bool IsSubject([NotNullWhen(true)] string? value) => value is { Length: <= MaxSubjectLength };

    public static bool IsBody([NotNullWhen(true)] string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= MaxBodyLength;

    /// <summary>Not the text, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => $"Mail of {Body.Length} characters";
}
