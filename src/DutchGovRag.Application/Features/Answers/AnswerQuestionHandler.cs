using DutchGovRag.Application.Features.Search;
using DutchGovRag.Application.Models;
using DutchGovRag.Domain.Questions;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Answers;

/// <summary>Answers a question from what the reader may see: finds the closest chunks and lets a language model use only those.</summary>
public sealed class AnswerQuestionHandler(SearchLawsHandler search, IChatClient chatClient, ModelLimiter limiter)
{
    /// <summary>More chunks raise the chance that the right article is included, but make the model slower.</summary>
    private const int SourceCount = 5;

    public async Task<AnswerResult> HandleAsync(Question question, Reader reader, CancellationToken cancellationToken)
    {
        // Here and not in a host, so every way to ask a question has the limit.
        using var lease = limiter.Acquire(reader.Id);
        if (!lease.IsAcquired)
        {
            return new AnswerResult.Busy();
        }

        var results = await search.HandleAsync(question, reader, SourceCount, cancellationToken);
        if (results.Count == 0)
        {
            return new AnswerResult.NotFound();
        }

        var sources = results.Select(result => result.Chunk).ToList();

        // Temperature 0: the most likely answer, not a creative one.
        var response = await chatClient.GetResponseAsync(
            AnswerPrompt.Create(question.Value, sources), new ChatOptions { Temperature = 0 }, cancellationToken);

        return AnswerParser.Parse(response.Text, sources) is { } answer
            ? new AnswerResult.Found(answer with { Model = response.ModelId })
            : new AnswerResult.NotFound();
    }
}
