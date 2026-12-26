using System.Globalization;
using DutchGovRag.Domain.Calendar;
using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Web.Components.Pages.WooRequests;

/// <summary>What the values of a request are called for the employee.</summary>
internal static class DutchText
{
    private static readonly CultureInfo Dutch = CultureInfo.GetCultureInfo("nl-NL");

    public static string Of(DateOnly day) => day.ToString("d MMMM yyyy", Dutch);

    public static string Of(DateTimeOffset moment) => DutchCalendar.ToLocalTime(moment).ToString("d MMMM yyyy HH:mm", Dutch);

    public static string Of(WooRequestStatus status) => status switch
    {
        WooRequestStatus.ToReview => "Te beoordelen",
        WooRequestStatus.Approved => "Goedgekeurd",
        WooRequestStatus.Rejected => "Afgewezen",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    public static string Of(WooRequestAction action) => action switch
    {
        WooRequestAction.Submitted => "Mail ingevoerd",
        WooRequestAction.Corrected => "Aangepast",
        WooRequestAction.Approved => "Goedgekeurd",
        WooRequestAction.Rejected => "Afgewezen",
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };

    public static string Of(WooRequestField field) => field switch
    {
        WooRequestField.Applicant => "aanvrager",
        WooRequestField.RequestedInformation => "gevraagde informatie",
        WooRequestField.Period => "periode",
        WooRequestField.ReceivedOn => "ontvangen op",
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };

    public static string Of(ProposalProblem problem)
    {
        var field = problem.Field switch
        {
            ProposalField.Applicant => "Aanvrager",
            ProposalField.RequestedInformation => "Gevraagde informatie",
            ProposalField.Period => "Periode",
            _ => throw new ArgumentOutOfRangeException(nameof(problem)),
        };

        return problem.Reason switch
        {
            ProblemReason.Missing => $"{field}: niet gevonden in de mail.",
            ProblemReason.NotInMail => $"{field}: de AI noemde iets dat niet in de mail staat. Dat is weggelaten.",
            ProblemReason.TooMany => $"{field}: er wordt misschien meer gevraagd dan hier staat.",
            _ => throw new ArgumentOutOfRangeException(nameof(problem)),
        };
    }
}
