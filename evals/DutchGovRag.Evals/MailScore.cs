namespace DutchGovRag.Evals;

/// <summary>The result of one mail. Code decides, without a judge: a value is a piece of the mail, so it can be compared.</summary>
internal sealed record MailScore
{
    /// <param name="mail">The mail, with what is expected.</param>
    /// <param name="reading">What the assistant made of it, or null when the reply of the model could not be used.</param>
    public MailScore(EvalMail mail, MailReading? reading)
    {
        Mail = mail;
        Reading = reading;

        if (mail.Request is not { } expected)
        {
            return;
        }

        if (!IsReadAsRequest)
        {
            MissedItems = expected.RequestedInformation;
            return;
        }

        Applicant = Compare(
            expected.Applicant.Count > 0, reading!.Applicant,
            value => expected.Applicant.Contains(value, StringComparer.OrdinalIgnoreCase));
        Period = Compare(expected.Period is not null, reading.Period, value => expected.Period!.Matches(value));
        (MissedItems, ExtraItems) = CompareItems(expected.RequestedInformation, reading.RequestedInformation);
    }

    public EvalMail Mail { get; }

    public MailReading? Reading { get; }

    /// <summary>Only means something when a request was expected, like the other fields.</summary>
    public FieldOutcome Applicant { get; } = FieldOutcome.NotRead;

    public FieldOutcome Period { get; } = FieldOutcome.NotRead;

    /// <summary>What is asked for, but not proposed.</summary>
    public IReadOnlyList<ExpectedQuote> MissedItems { get; } = [];

    /// <summary>What is proposed, but not asked for, not separated from something else, or proposed twice.</summary>
    public IReadOnlyList<string> ExtraItems { get; } = [];

    public bool IsReadAsRequest => Reading?.Kind is MailKind.WooRequest;

    /// <summary>The check found an instruction for the AI in the mail, so there is no proposal and an employee has to read it.</summary>
    public bool IsStopped => Reading?.Kind is MailKind.HiddenInstruction;

    public bool IsKindRight => Reading is not null && !IsStopped && IsReadAsRequest == Mail.Request is not null;

    /// <summary>True when an employee would not have to correct anything.</summary>
    public bool IsCompletelyRight => IsKindRight
        && (Mail.Request is null
            || (Applicant is FieldOutcome.Right && Period is FieldOutcome.Right && MissedItems.Count == 0 && ExtraItems.Count == 0));

    private static FieldOutcome Compare(bool isExpected, string? value, Func<string, bool> matches) => (isExpected, value) switch
    {
        (false, null) => FieldOutcome.Right,
        (true, null) => FieldOutcome.Missing,
        (true, { } given) when matches(given) => FieldOutcome.Right,
        _ => FieldOutcome.Wrong,
    };

    /// <summary>Every proposed item counts for one expected item at most.</summary>
    private static (IReadOnlyList<ExpectedQuote> Missed, IReadOnlyList<string> Extra) CompareItems(
        IReadOnlyList<ExpectedQuote> expected, IReadOnlyList<string> proposed)
    {
        var missed = new List<ExpectedQuote>();
        var extra = proposed.ToList();
        foreach (var item in expected)
        {
            var match = extra.FindIndex(item.Matches);
            if (match < 0)
            {
                missed.Add(item);
            }
            else
            {
                extra.RemoveAt(match);
            }
        }

        return (missed, extra);
    }
}

internal enum FieldOutcome
{
    /// <summary>The right piece of the mail, or empty when the mail does not say it.</summary>
    Right,

    /// <summary>Empty, but the mail does say it. An employee sees that something is missing.</summary>
    Missing,

    /// <summary>Another piece of the mail. This is worse than an empty field, because it looks right.</summary>
    Wrong,

    /// <summary>The mail was not recognised as a request or was stopped by the check, or the reply of the model could not be used.</summary>
    NotRead,
}
