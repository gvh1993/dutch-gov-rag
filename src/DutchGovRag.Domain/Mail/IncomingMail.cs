using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace DutchGovRag.Domain.Mail;

/// <summary>An e-mail that someone sent to the organisation. Everything in it was written by an outsider.</summary>
/// <remarks>
/// The limits are in bytes of UTF-8, because a token of a language model is at least one byte. So a mail that fits always
/// leaves room for the instructions. A limit in characters does not: rare characters take several tokens each, and an
/// outsider could use them to push the instructions out.
/// </remarks>
public sealed record IncomingMail
{
    /// <summary>An address has at most 254 characters; this leaves room for a name.</summary>
    public const int MaxSenderBytes = 320;

    public const int MaxSubjectBytes = 500;

    /// <summary>About three pages of Dutch text.</summary>
    public const int MaxBodyBytes = 5500;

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
        !string.IsNullOrWhiteSpace(value) && Encoding.UTF8.GetByteCount(value) <= MaxSenderBytes;

    public static bool IsSubject([NotNullWhen(true)] string? value) =>
        value is not null && Encoding.UTF8.GetByteCount(value) <= MaxSubjectBytes;

    public static bool IsBody([NotNullWhen(true)] string? value) =>
        !string.IsNullOrWhiteSpace(value) && Encoding.UTF8.GetByteCount(value) <= MaxBodyBytes;

    /// <summary>Not the text, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => $"Mail of {Body.Length} characters";
}
