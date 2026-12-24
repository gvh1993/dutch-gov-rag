using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Domain.Mail;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Mail;

/// <summary>Reads a mail and proposes what to record. It stores nothing: an employee has to decide first.</summary>
public sealed class ReadMailHandler(IChatClient chatClient, AnswerLimiter limiter)
{
    public async Task<ReadMailResult> HandleAsync(IncomingMail mail, Reader reader, CancellationToken cancellationToken)
    {
        // The same limit as for answers, because it is the same model that is kept busy.
        using var lease = limiter.Acquire(reader.Id);
        if (!lease.IsAcquired)
        {
            return new ReadMailResult.Busy();
        }

        var response = await chatClient.GetResponseAsync(MailPrompt.Create(mail), MailPrompt.CreateOptions(), cancellationToken);

        return MailReplyParser.Parse(response.Text, mail) is { } proposal
            ? new ReadMailResult.Read(proposal with { Model = response.ModelId })
            : new ReadMailResult.Failed();
    }
}
