using DutchGovRag.Application.Features.Mail;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>Puts a mail in the list of requests to review, with the proposal of the language model.</summary>
public sealed class SubmitMailHandler(ReadMailHandler reader, IWooRequestStore store, TimeProvider clock)
{
    /// <summary>For a provider that does not report its model. The employee still has to know that the values come from an AI.</summary>
    internal const string UnknownModel = "unknown";

    public async Task<SubmitMailResult> HandleAsync(IncomingMail mail, DateOnly receivedOn, Employee by, CancellationToken cancellationToken)
    {
        switch (await reader.HandleAsync(mail, by.Id, cancellationToken))
        {
            case ReadMailResult.WooRequest found:
                return await AddAsync(
                    WooRequest.FromProposal(mail, found.Proposal, found.Model ?? UnknownModel, receivedOn, by, clock.GetUtcNow()), cancellationToken);
            case ReadMailResult.OtherMail:
                return new SubmitMailResult.OtherMail();
            case ReadMailResult.TooLong:
                return new SubmitMailResult.TooLong();
            case ReadMailResult.HiddenInstruction:
                return new SubmitMailResult.HiddenInstruction();
            case ReadMailResult.Busy:
                return new SubmitMailResult.Busy();
            default:
                return new SubmitMailResult.Failed();
        }
    }

    /// <summary>
    /// For a mail that the model cannot or may not read, or that it does not see as a request. The legal period runs anyway, so a
    /// model must never be able to keep a request out.
    /// </summary>
    public Task<SubmitMailResult> HandleWithoutModelAsync(
        IncomingMail mail, DateOnly receivedOn, Employee by, CancellationToken cancellationToken) =>
        AddAsync(WooRequest.WithoutProposal(mail, receivedOn, by, clock.GetUtcNow()), cancellationToken);

    private async Task<SubmitMailResult> AddAsync(WooRequest request, CancellationToken cancellationToken)
    {
        await store.AddAsync(request, cancellationToken);

        return new SubmitMailResult.Submitted(request.Id);
    }
}
