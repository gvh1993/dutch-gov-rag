namespace DutchGovRag.Application.Features.Mail;

public enum MailKind
{
    /// <summary>Anything that is not read any further yet, such as an objection or a complaint.</summary>
    Other,

    /// <summary>A request for information under the Wet open overheid (Woo).</summary>
    WooRequest,
}
