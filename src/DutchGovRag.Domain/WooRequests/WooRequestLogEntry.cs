namespace DutchGovRag.Domain.WooRequests;

/// <summary>One thing that an employee did with a request. Only <see cref="WooRequest"/> adds them, and nothing changes them.</summary>
public sealed class WooRequestLogEntry
{
    internal WooRequestLogEntry(int number, DateTimeOffset at, Employee by, WooRequestAction action)
    {
        Number = number;
        // To microseconds, as a database keeps it, so an entry is the same before and after it is stored.
        At = new DateTimeOffset(at.UtcTicks - (at.UtcTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero);
        By = by;
        Action = action;
    }

    /// <summary>For the storage, which fills in the properties.</summary>
    private WooRequestLogEntry() => By = null!;

    /// <summary>The place in the log, from 1. Time is not enough: the corrections and the approval happen at the same moment.</summary>
    public int Number { get; private init; }

    /// <summary>In UTC.</summary>
    public DateTimeOffset At { get; private init; }

    public Employee By { get; private init; }

    public WooRequestAction Action { get; private init; }

    /// <summary>The field that was corrected. Only for <see cref="WooRequestAction.Corrected"/>.</summary>
    public WooRequestField? Field { get; internal init; }

    /// <summary>The value before the correction, or null when it was empty.</summary>
    public string? OldValue { get; internal init; }

    /// <summary>The value after the correction, or null when it was made empty.</summary>
    public string? NewValue { get; internal init; }

    /// <summary>Only for <see cref="WooRequestAction.Rejected"/>.</summary>
    public string? Reason { get; internal init; }

    /// <summary>Not the values, so they do not end up in a log file by accident (ADR 8).</summary>
    public override string ToString() => $"{Action} at {At:O}";
}

public enum WooRequestAction
{
    /// <summary>Put the mail in the system. It still has to be reviewed.</summary>
    Submitted,

    /// <summary>Changed a value of the proposal before approving it.</summary>
    Corrected,

    Approved,

    /// <summary>Decided that this mail should not be recorded as a request.</summary>
    Rejected,
}

public enum WooRequestField
{
    Applicant,
    RequestedInformation,
    Period,
    ReceivedOn,
}
