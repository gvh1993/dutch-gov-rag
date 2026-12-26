using System.ComponentModel.DataAnnotations;
using DutchGovRag.Domain.Calendar;
using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Web.Components.Pages.WooRequests;

/// <summary>Shows the rule of the domain for the day of receipt as a message at the field.</summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class ReceivedOnAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var today = DutchCalendar.DateOf(validationContext.GetRequiredService<TimeProvider>().GetUtcNow());

        // Empty is for the attribute Required.
        return value is not DateOnly day || WooRequest.CanBeReceivedOn(day, today)
            ? ValidationResult.Success
            : new ValidationResult("Kies een dag sinds 1 mei 2022 (het begin van de Woo) die niet in de toekomst ligt.", [validationContext.MemberName!]);
    }
}
