using System.ComponentModel.DataAnnotations;
using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Web.Security;
using Microsoft.AspNetCore.Components;

namespace DutchGovRag.Web.Components.Pages.WooRequests;

/// <summary>Puts a mail in the list of requests to review, with or without the help of the model.</summary>
public sealed partial class SubmitMail(SubmitMailHandler handler, ILogger<SubmitMail> logger)
{
    private bool _waiting;
    private bool _failed;
    private SubmitMailResult? _result;

    [SupplyParameterFromForm]
    private MailForm? Input { get; set; }

    [CascadingParameter]
    private HttpContext HttpContext { get; set; } = null!;

    protected override void OnInitialized() => Input ??= new();

    private async Task SubmitAsync()
    {
        _waiting = true;
        try
        {
            var mail = new IncomingMail(Input!.Sender!, Input.Subject ?? "", Input.Body!);
            var employee = HttpContext.User.ToEmployee();

            _result = Input.WithoutModel
                ? await handler.HandleWithoutModelAsync(mail, Input.ReceivedOn!.Value, employee, HttpContext.RequestAborted)
                : await handler.HandleAsync(mail, Input.ReceivedOn!.Value, employee, HttpContext.RequestAborted);
        }
        catch (Exception exception) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            // The first part of the page has been sent, so the error page can no longer take its place.
            LogFailed(exception);
            _failed = true;
        }

        _waiting = false;
    }

    // Never log the mail: it contains personal data (ADR 8).
    [LoggerMessage(LogLevel.Error, "Submitting a mail failed.")]
    private partial void LogFailed(Exception exception);

    private sealed class MailForm
    {
        [Required(ErrorMessage = "Vul de afzender in.")]
        [StringLength(500, ErrorMessage = "Gebruik hoogstens {1} tekens.")]
        public string? Sender { get; set; }

        [StringLength(1000, ErrorMessage = "Gebruik hoogstens {1} tekens.")]
        public string? Subject { get; set; }

        /// <summary>Empty at first, and not today: the deadline depends on it, so it has to be a choice.</summary>
        [Required(ErrorMessage = "Vul in wanneer de mail is ontvangen.")]
        [ReceivedOn]
        public DateOnly? ReceivedOn { get; set; }

        [Required(ErrorMessage = "Vul de tekst van de mail in.")]
        [StringLength(50_000, ErrorMessage = "Gebruik hoogstens {1} tekens.")]
        public string? Body { get; set; }

        public bool WithoutModel { get; set; }
    }
}
