using System.Globalization;
using DutchGovRag.Domain.Calendar;
using DutchGovRag.Domain.Mail;

namespace DutchGovRag.Domain.WooRequests;

/// <summary>
/// A mail that asks for information, from the moment it comes in. Until an employee approves it, its values are only a
/// proposal. Everything that happens to it is in its log, because there is no other way to change it.
/// </summary>
public sealed class WooRequest
{
    /// <summary>The Woo is in force since this day.</summary>
    private static readonly DateOnly FirstDayOfTheWoo = new(2022, 5, 1);

    private readonly List<ProposalProblem> _problems = [];
    private readonly List<WooRequestLogEntry> _log = [];

    private WooRequest(IncomingMail mail, DateOnly receivedOn, Employee by, DateTimeOffset now)
    {
        if (!CanBeReceivedOn(receivedOn, DutchCalendar.DateOf(now)))
        {
            throw new ArgumentOutOfRangeException(nameof(receivedOn));
        }

        Id = Guid.CreateVersion7(now);
        Mail = mail;
        ReceivedOn = receivedOn;
        AddToLog(now, by, WooRequestAction.Submitted);
    }

    /// <summary>For the storage, which fills in the properties.</summary>
    private WooRequest() => Mail = null!;

    public Guid Id { get; private init; }

    public IncomingMail Mail { get; private init; }

    public DateOnly ReceivedOn { get; private set; }

    /// <summary>Not stored but calculated, so it always belongs to the day on which the mail was received.</summary>
    public DecisionDeadline Deadline => DecisionDeadline.ForRequestReceivedOn(ReceivedOn);

    public WooRequestStatus Status { get; private set; }

    /// <summary>Null as long as nobody knows it.</summary>
    public string? Applicant { get; private set; }

    public IReadOnlyList<string> RequestedInformation { get; private set; } = [];

    public string? Period { get; private set; }

    /// <summary>What the employee has to look at. Stays the same after the review.</summary>
    public IReadOnlyList<ProposalProblem> Problems => _problems;

    /// <summary>The language model that read the mail. Null when there is no proposal, because an employee reads the mail without help.</summary>
    public string? Model { get; private init; }

    /// <summary>In the order in which it happened.</summary>
    public IReadOnlyList<WooRequestLogEntry> Log => [.. _log.OrderBy(entry => entry.Number)];

    /// <summary>A date in the future is a mistake, and so is one before the law existed.</summary>
    public static bool CanBeReceivedOn(DateOnly day, DateOnly today) => day >= FirstDayOfTheWoo && day <= today;

    /// <summary>A mail that a language model has read.</summary>
    public static WooRequest FromProposal(
        IncomingMail mail, WooRequestProposal proposal, string model, DateOnly receivedOn, Employee by, DateTimeOffset now)
    {
        var request = new WooRequest(mail, receivedOn, by, now)
        {
            Applicant = proposal.Applicant?.Text,
            RequestedInformation = [.. proposal.RequestedInformation.Select(quote => quote.Text)],
            Period = proposal.Period?.Text,
            Model = model,
        };
        request._problems.AddRange(proposal.Problems);

        return request;
    }

    /// <summary>A mail that the employee reads without help, for example because the model did not see a request in it.</summary>
    public static WooRequest WithoutProposal(IncomingMail mail, DateOnly receivedOn, Employee by, DateTimeOffset now) =>
        new(mail, receivedOn, by, now);

    /// <summary>Records the request with the values that the employee gives. What differs from the proposal goes in the log.</summary>
    public void Approve(WooRequestDetails details, Employee by, DateTimeOffset now)
    {
        RequireReviewable();
        if (!CanBeReceivedOn(details.ReceivedOn, DutchCalendar.DateOf(now)))
        {
            throw new ArgumentOutOfRangeException(nameof(details));
        }

        LogCorrection(WooRequestField.Applicant, Applicant, details.Applicant);
        LogCorrection(WooRequestField.RequestedInformation, ToText(RequestedInformation), ToText(details.RequestedInformation));
        LogCorrection(WooRequestField.Period, Period, details.Period);
        LogCorrection(WooRequestField.ReceivedOn, ToText(ReceivedOn), ToText(details.ReceivedOn));

        Applicant = details.Applicant;
        RequestedInformation = details.RequestedInformation;
        Period = details.Period;
        ReceivedOn = details.ReceivedOn;
        Status = WooRequestStatus.Approved;
        AddToLog(now, by, WooRequestAction.Approved);

        void LogCorrection(WooRequestField field, string? oldValue, string? newValue)
        {
            if (oldValue != newValue)
            {
                AddToLog(now, by, WooRequestAction.Corrected, field, oldValue, newValue);
            }
        }
    }

    /// <summary>Decides that this mail is not a request to record, such as a complaint or a duplicate. Not a decision on the request itself.</summary>
    public void Reject(string reason, Employee by, DateTimeOffset now)
    {
        RequireReviewable();
        if (!IsReason(reason))
        {
            throw new ArgumentException("A rejection needs a reason.", nameof(reason));
        }

        Status = WooRequestStatus.Rejected;
        AddToLog(now, by, WooRequestAction.Rejected, reason: reason.Trim());
    }

    public static bool IsReason(string? value) => !string.IsNullOrWhiteSpace(value);

    /// <summary>Not the data, so it does not end up in a log file by accident (ADR 8).</summary>
    public override string ToString() => $"Request {Id}, {Status}";

    private void AddToLog(
        DateTimeOffset at,
        Employee by,
        WooRequestAction action,
        WooRequestField? field = null,
        string? oldValue = null,
        string? newValue = null,
        string? reason = null) =>
        _log.Add(new WooRequestLogEntry(_log.Count + 1, at, by, action) { Field = field, OldValue = oldValue, NewValue = newValue, Reason = reason });

    private void RequireReviewable()
    {
        if (Status != WooRequestStatus.ToReview)
        {
            throw new InvalidOperationException("This request has already been reviewed.");
        }
    }

    private static string? ToText(IReadOnlyList<string> items) => items.Count == 0 ? null : string.Join('\n', items);

    private static string ToText(DateOnly date) => date.ToString("O", CultureInfo.InvariantCulture);
}
