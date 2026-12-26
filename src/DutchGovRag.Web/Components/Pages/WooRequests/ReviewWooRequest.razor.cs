using System.ComponentModel.DataAnnotations;
using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Domain.WooRequests;
using DutchGovRag.Web.Security;
using Microsoft.AspNetCore.Components;

namespace DutchGovRag.Web.Components.Pages.WooRequests;

/// <summary>Shows a request next to its mail, so an employee can compare them and decide.</summary>
public sealed partial class ReviewWooRequest(
    GetWooRequestHandler get, ApproveWooRequestHandler approve, RejectWooRequestHandler reject, NavigationManager navigation)
{
    private WooRequest? _request;
    private bool _alreadyReviewed;

    /// <summary>Also for a form that is sent when someone else was earlier: Blazor only accepts a form that is on the page.</summary>
    private bool _showForms;

    [Parameter]
    public Guid Id { get; set; }

    [SupplyParameterFromForm(FormName = "approve")]
    private ApprovalForm? Approval { get; set; }

    [SupplyParameterFromForm(FormName = "reject")]
    private RejectionForm? Rejection { get; set; }

    [CascadingParameter]
    private HttpContext HttpContext { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await LoadRequestAsync();
        _showForms = _request?.Status == WooRequestStatus.ToReview || HttpMethods.IsPost(HttpContext.Request.Method);
        Rejection ??= new();
        Approval ??= new()
        {
            Applicant = _request?.Applicant,
            RequestedInformation = _request is null ? null : string.Join('\n', _request.RequestedInformation),
            Period = _request?.Period,
            ReceivedOn = _request?.ReceivedOn,
        };
    }

    private async Task ApproveAsync()
    {
        var details = new WooRequestDetails(
            Approval!.Applicant!, Approval.RequestedInformation!.Split('\n'), Approval.Period, Approval.ReceivedOn!.Value);

        await ShowResultAsync(await approve.HandleAsync(Id, details, HttpContext.User.ToEmployee(), HttpContext.RequestAborted));
    }

    private async Task RejectAsync() =>
        await ShowResultAsync(await reject.HandleAsync(Id, Rejection!.Reason!, HttpContext.User.ToEmployee(), HttpContext.RequestAborted));

    private async Task ShowResultAsync(ReviewResult result)
    {
        if (result is ReviewResult.Done)
        {
            // Opens the page again with a GET, so a refresh does not send the form a second time.
            navigation.NavigateTo($"/woo-verzoeken/{Id}");
            return;
        }

        _showForms = false;
        _alreadyReviewed = result is ReviewResult.AlreadyReviewed;
        await LoadRequestAsync();
    }

    private async Task LoadRequestAsync()
    {
        _request = await get.HandleAsync(Id, HttpContext.RequestAborted) is GetWooRequestResult.Found found ? found.Request : null;
        if (_request is null)
        {
            navigation.NotFound();
        }
    }

    private sealed class ApprovalForm
    {
        [Required(ErrorMessage = "Vul de aanvrager in.")]
        [StringLength(500, ErrorMessage = "Gebruik hoogstens {1} tekens.")]
        public string? Applicant { get; set; }

        [Required(ErrorMessage = "Vul in wat er wordt gevraagd.")]
        [StringLength(20_000, ErrorMessage = "Gebruik hoogstens {1} tekens.")]
        public string? RequestedInformation { get; set; }

        [StringLength(500, ErrorMessage = "Gebruik hoogstens {1} tekens.")]
        public string? Period { get; set; }

        [Required(ErrorMessage = "Vul in wanneer de mail is ontvangen.")]
        [ReceivedOn]
        public DateOnly? ReceivedOn { get; set; }
    }

    private sealed class RejectionForm
    {
        [Required(ErrorMessage = "Vul een reden in.")]
        [StringLength(1000, ErrorMessage = "Gebruik hoogstens {1} tekens.")]
        public string? Reason { get; set; }
    }
}
