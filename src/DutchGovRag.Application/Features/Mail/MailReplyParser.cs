using System.Text.Json;
using DutchGovRag.Domain.Mail;

namespace DutchGovRag.Application.Features.Mail;

/// <summary>
/// Checks the reply of the language model. The form of the reply is enforced while the model writes, but not what it
/// says. So only words that are really in the mail become part of the proposal.
/// </summary>
internal static class MailReplyParser
{
    /// <summary>Gets the proposal, or null when the reply does not have the form that was asked for.</summary>
    public static MailProposal? Parse(string reply, IncomingMail mail)
    {
        if (Deserialize(reply) is not { Applicant: not null, RequestedInformation: not null, Period: not null, Kind: not null } extraction)
        {
            return null;
        }

        // The other fields only mean something for a request.
        return extraction.Kind == MailPrompt.WooRequest ? CreateRequest(extraction, mail) : new MailProposal(MailKind.Other);
    }

    private static MailProposal CreateRequest(MailExtraction extraction, IncomingMail mail)
    {
        var problems = new List<MailProblem>();
        var applicant = Check(MailField.Applicant, [extraction.Applicant], isRequired: true, [mail.Sender, mail.Subject, mail.Body]);
        var requested = Check(
            MailField.RequestedInformation, extraction.RequestedInformation!, isRequired: true, [mail.Subject, mail.Body]);
        // Also when some of them are the same: the model stopped there, so there can be more.
        if (extraction.RequestedInformation!.Count > MailPrompt.MaxRequestedItems)
        {
            problems.Add(new MailProblem(MailField.RequestedInformation, MailProblemReason.TooMany));
        }

        var period = Check(MailField.Period, [extraction.Period], isRequired: false, [mail.Subject, mail.Body]);

        return new MailProposal(MailKind.WooRequest)
        {
            Applicant = applicant.FirstOrDefault(),
            RequestedInformation = [.. requested.Take(MailPrompt.MaxRequestedItems)],
            Period = period.FirstOrDefault(),
            Problems = problems,
        };

        List<string> Check(MailField field, IEnumerable<string?> values, bool isRequired, string[] parts)
        {
            var given = values.Where(value => !string.IsNullOrWhiteSpace(value)).ToList();
            var found = given.Select(value => MailQuote.Find(value!, parts)).ToList();

            if (found.Contains(null))
            {
                problems.Add(new MailProblem(field, MailProblemReason.NotInMail));
            }
            else if (isRequired && given.Count == 0)
            {
                problems.Add(new MailProblem(field, MailProblemReason.Missing));
            }

            return [.. found.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];
        }
    }

    private static MailExtraction? Deserialize(string reply)
    {
        try
        {
            return JsonSerializer.Deserialize<MailExtraction>(reply, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            // For example a reply that was cut off. The exception is not passed on, because it can repeat a part of the mail.
            return null;
        }
    }
}
