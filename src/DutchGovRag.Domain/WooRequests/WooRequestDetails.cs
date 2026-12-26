using System.Diagnostics.CodeAnalysis;

namespace DutchGovRag.Domain.WooRequests;

/// <summary>What an employee says that the request is about. Unlike a proposal it is always complete.</summary>
public sealed class WooRequestDetails
{
    public WooRequestDetails(string applicant, IReadOnlyList<string> requestedInformation, string? period, DateOnly receivedOn)
    {
        if (!IsApplicant(applicant) || !IsRequestedInformation(requestedInformation))
        {
            // Without the values: they are personal data, and exceptions end up in logs (ADR 8).
            throw new ArgumentException("A request needs an applicant and something that is asked for.");
        }

        Applicant = applicant.Trim();
        RequestedInformation = [.. requestedInformation.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim())];
        Period = string.IsNullOrWhiteSpace(period) ? null : period.Trim();
        ReceivedOn = receivedOn;
    }

    public string Applicant { get; }

    public IReadOnlyList<string> RequestedInformation { get; }

    /// <summary>Null when the mail does not name one.</summary>
    public string? Period { get; }

    public DateOnly ReceivedOn { get; }

    public static bool IsApplicant([NotNullWhen(true)] string? value) => !string.IsNullOrWhiteSpace(value);

    public static bool IsRequestedInformation([NotNullWhen(true)] IReadOnlyList<string>? items) =>
        items is not null && items.Any(item => !string.IsNullOrWhiteSpace(item));

    /// <summary>Not the data, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => $"Details with {RequestedInformation.Count} requested items";
}
