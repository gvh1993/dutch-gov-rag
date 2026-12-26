using DutchGovRag.Domain.Mail;

namespace DutchGovRag.Domain.WooRequests;

/// <summary>
/// What someone seems to ask for under the Wet open overheid (Woo), for an employee to check. It only has words of the
/// mail, but they can still be the wrong ones.
/// </summary>
public sealed class WooRequestProposal
{
    /// <summary>As many as an employee can still compare with the mail.</summary>
    public const int MaxRequestedItems = 20;

    private readonly List<ProposalProblem> _problems = [];

    private WooRequestProposal(IncomingMail mail, string applicant, IReadOnlyList<string> requestedInformation, string period)
    {
        Applicant = Find(ProposalField.Applicant, [applicant], mail.FindName, isRequired: true).FirstOrDefault();

        var requested = Find(ProposalField.RequestedInformation, requestedInformation, mail.FindQuote, isRequired: true);
        RequestedInformation = [.. requested.Take(MaxRequestedItems)];
        // Also when some of them are the same: whoever read the mail stopped there, so there can be more.
        if (requestedInformation.Count > MaxRequestedItems)
        {
            _problems.Add(new ProposalProblem(ProposalField.RequestedInformation, ProblemReason.TooMany));
        }

        Period = Find(ProposalField.Period, [period], mail.FindQuote, isRequired: false).FirstOrDefault();
    }

    /// <summary>The name of the person who asks, or null when it was not found.</summary>
    public MailQuote? Applicant { get; }

    /// <summary>What the person wants to receive.</summary>
    public IReadOnlyList<MailQuote> RequestedInformation { get; }

    /// <summary>The period that the information is about, or null when it was not found.</summary>
    public MailQuote? Period { get; }

    public IReadOnlyList<ProposalProblem> Problems => _problems;

    /// <summary>
    /// Makes a proposal from what a reader of the mail, such as a language model, says that it contains. What is not
    /// really in the mail is left out and becomes a problem. An empty text means that the reader did not find it.
    /// </summary>
    public static WooRequestProposal Create(
        IncomingMail mail, string applicant, IReadOnlyList<string> requestedInformation, string period) =>
        new(mail, applicant, requestedInformation, period);

    /// <summary>Not the data, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => $"Proposal with {RequestedInformation.Count} requested items";

    private List<MailQuote> Find(ProposalField field, IReadOnlyList<string> values, Func<string, MailQuote?> find, bool isRequired)
    {
        var suggested = values.Where(value => !string.IsNullOrWhiteSpace(value)).ToList();
        var found = suggested.Select(find).ToList();

        if (found.Contains(null))
        {
            _problems.Add(new ProposalProblem(field, ProblemReason.NotInMail));
        }
        else if (isRequired && suggested.Count == 0)
        {
            _problems.Add(new ProposalProblem(field, ProblemReason.Missing));
        }

        return [.. found.OfType<MailQuote>().Distinct()];
    }
}
