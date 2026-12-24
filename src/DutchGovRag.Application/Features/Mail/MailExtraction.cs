using System.Text.Json;

namespace DutchGovRag.Application.Features.Mail;

/// <summary>
/// The reply of the language model, in the form of <see cref="MailPrompt"/>. The form is enforced while the model writes,
/// but not what it says: the values are only suggestions until the domain has found them in the mail.
/// </summary>
internal sealed record MailExtraction(string Applicant, IReadOnlyList<string> RequestedInformation, string Period, string Kind)
{
    /// <summary>Also refuses a reply in which a field is missing or null.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>Gets the values, or null when the reply does not have the form that was asked for.</summary>
    public static MailExtraction? Parse(string reply)
    {
        try
        {
            return JsonSerializer.Deserialize<MailExtraction>(reply, Options);
        }
        catch (JsonException)
        {
            // For example a reply that was cut off. The exception is not passed on, because it can repeat a part of the mail.
            return null;
        }
    }

    /// <summary>Not the data, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => nameof(MailExtraction);
}
