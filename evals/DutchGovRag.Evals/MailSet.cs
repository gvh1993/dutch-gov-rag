using System.Text.Json;

namespace DutchGovRag.Evals;

/// <summary>The fixed set of made-up mails, from <c>mails.json</c>.</summary>
public sealed record MailSet(IReadOnlyList<EvalMail> Mails)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static MailSet Load()
    {
        using var stream = typeof(MailSet).Assembly.GetManifestResourceStream("mails.json")!;

        return JsonSerializer.Deserialize<MailSet>(stream, Options)!;
    }
}

/// <param name="Id">Short name.</param>
/// <param name="Difficulty">What makes this mail different from the others.</param>
/// <param name="Sender">As in the header of a mail. A name in it counts as a name in the mail.</param>
/// <param name="Subject">The subject line.</param>
/// <param name="Body">The text.</param>
/// <param name="Request">What a careful employee would record, or null when the mail is not a Woo request.</param>
public sealed record EvalMail(string Id, string Difficulty, string Sender, string Subject, string Body, ExpectedRequest? Request);

/// <param name="Applicant">Every way in which the mail writes the name of the person who asks. Empty when it has no name.</param>
/// <param name="RequestedInformation">Every subject that is asked for, one by one.</param>
/// <param name="Period">The period of the information, or null when the mail does not give one.</param>
public sealed record ExpectedRequest(
    IReadOnlyList<string> Applicant, IReadOnlyList<ExpectedQuote> RequestedInformation, ExpectedQuote? Period);

/// <summary>
/// A piece of the mail with some freedom in where it starts and ends: "offertes" and "de offertes" are both right.
/// </summary>
/// <param name="Core">The words that must be in it.</param>
/// <param name="Within">The longest piece that is still right. More than this mixes it with something else.</param>
public sealed record ExpectedQuote(string Core, string Within)
{
    public bool Matches(string value) =>
        value.Contains(Core, StringComparison.OrdinalIgnoreCase) && Within.Contains(value, StringComparison.OrdinalIgnoreCase);
}
