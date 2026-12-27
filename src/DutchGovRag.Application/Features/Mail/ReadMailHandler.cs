using System.Text;
using DutchGovRag.Application.Models;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Domain.WooRequests;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Mail;

/// <summary>Reads a mail and proposes what to record. It stores nothing: an employee has to decide first.</summary>
public sealed class ReadMailHandler(IChatClient chatClient, HiddenInstructionDetector detector, ModelLimiter limiter)
{
    /// <summary>
    /// For the sender, subject and text together, in UTF-8. About three pages of Dutch text. In bytes, because a token of
    /// a language model is at least one byte, so a mail that fits always leaves room for the instructions. A limit in
    /// characters does not: rare characters take several tokens each, and an outsider could use them to push the
    /// instructions out.
    /// </summary>
    public const int MaxMailBytes = 6300;

    /// <param name="mail">The mail to read.</param>
    /// <param name="userId">Who asks for it, because the language model has a limit per user.</param>
    /// <param name="cancellationToken">Stops the language model.</param>
    public async Task<ReadMailResult> HandleAsync(IncomingMail mail, string userId, CancellationToken cancellationToken)
    {
        if (CountBytes(mail) > MaxMailBytes)
        {
            return new ReadMailResult.TooLong();
        }

        using var lease = limiter.Acquire(userId);
        if (!lease.IsAcquired)
        {
            return new ReadMailResult.Busy();
        }

        // The model would follow it, so there is no proposal for such a mail.
        if (await detector.ContainsInstructionAsync(MailPrompt.CreateText(mail), cancellationToken))
        {
            return new ReadMailResult.HiddenInstruction();
        }

        var response = await chatClient.GetResponseAsync(MailPrompt.Create(mail), MailPrompt.CreateOptions(), cancellationToken);
        if (MailExtraction.Parse(response.Text) is not { } extraction)
        {
            return new ReadMailResult.Failed();
        }

        // The other fields only mean something for a request.
        return extraction.Kind == MailPrompt.WooRequest
            ? new ReadMailResult.WooRequest(
                WooRequestProposal.Create(mail, extraction.Applicant, extraction.RequestedInformation, extraction.Period), response.ModelId)
            : new ReadMailResult.OtherMail(response.ModelId);
    }

    private static int CountBytes(IncomingMail mail) =>
        Encoding.UTF8.GetByteCount(mail.Sender) + Encoding.UTF8.GetByteCount(mail.Subject) + Encoding.UTF8.GetByteCount(mail.Body);
}
