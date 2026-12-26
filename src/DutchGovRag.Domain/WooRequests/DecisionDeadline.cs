using DutchGovRag.Domain.Calendar;

namespace DutchGovRag.Domain.WooRequests;

/// <summary>
/// The last day to decide on a request: four weeks, counted from the day after it was received (Woo, article 4.4), and
/// never on a weekend or holiday (Algemene termijnenwet, article 1). It does not know that the organisation postponed the
/// decision or that the period was suspended, so the real deadline can be later.
/// </summary>
public readonly record struct DecisionDeadline
{
    private const int DaysToDecide = 4 * 7;

    private DecisionDeadline(DateOnly date) => Date = date;

    public DateOnly Date { get; }

    public static DecisionDeadline ForRequestReceivedOn(DateOnly day) =>
        new(DutchCalendar.ThisOrNextWorkingDay(day.AddDays(DaysToDecide)));

    public bool HasPassedOn(DateOnly day) => day > Date;
}
