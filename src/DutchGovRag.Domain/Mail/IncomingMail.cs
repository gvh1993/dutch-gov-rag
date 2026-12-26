using System.Diagnostics.CodeAnalysis;

namespace DutchGovRag.Domain.Mail;

/// <summary>An e-mail that someone sent to the organisation. Everything in it was written by an outsider.</summary>
public sealed class IncomingMail
{
    public IncomingMail(string sender, string subject, string body)
    {
        if (!IsSender(sender) || subject is null || !IsBody(body))
        {
            // Without the text itself: a mail contains personal data, and exceptions end up in logs (ADR 8).
            throw new ArgumentException("A mail needs a sender and a text.");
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

    public static bool IsSender([NotNullWhen(true)] string? value) => !string.IsNullOrWhiteSpace(value);

    public static bool IsBody([NotNullWhen(true)] string? value) => !string.IsNullOrWhiteSpace(value);

    /// <summary>Finds words in what the sender wrote, or returns null when they are not there.</summary>
    public MailQuote? FindQuote(string words) => MailQuote.Find(words, Subject, Body);

    /// <summary>Finds a name, which can also be in front of the address of the sender. Returns null when it is not there.</summary>
    public MailQuote? FindName(string name) => MailQuote.Find(name, Sender, Subject, Body);

    /// <summary>Not the text, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => $"Mail of {Body.Length} characters";
}
