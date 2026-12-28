using DutchGovRag.Application.Features.Search;
using DutchGovRag.Application.Features.SearchQuestions;
using DutchGovRag.Application.Models;
using DutchGovRag.Domain.Questions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace DutchGovRag.Application.Features.Answers;

/// <summary>Answers a question from what the reader may see: finds the closest articles and lets a language model use only those.</summary>
public sealed class AnswerQuestionHandler(
    SearchLawsHandler search,
    SourceCollector sourceCollector,
    IChatClient chatClient,
    ModelLimiter limiter,
    IOptions<SearchQuestionSettings> searchQuestions)
{
    /// <summary>More texts make the model slower, and gave no better answers without the search questions (ADR 23).</summary>
    private const int SourceCount = 5;

    /// <summary>With the search questions, the right article often comes in place 6 to 10.</summary>
    private const int SourceCountWithSearchQuestions = 10;

    public async Task<AnswerResult> HandleAsync(Question question, Reader reader, CancellationToken cancellationToken)
    {
        // Here and not in a host, so every way to ask a question has the limit.
        using var lease = limiter.Acquire(reader.Id);
        if (!lease.IsAcquired)
        {
            return new AnswerResult.Busy();
        }

        var limit = searchQuestions.Value.Enabled ? SourceCountWithSearchQuestions : SourceCount;
        var results = await search.HandleAsync(question, reader, limit, cancellationToken);
        if (results.Count == 0)
        {
            return new AnswerResult.NotFound();
        }

        var sources = await sourceCollector.CollectAsync(results, reader, cancellationToken);

        // Temperature 0: the most likely answer, not a creative one.
        var response = await chatClient.GetResponseAsync(
            AnswerPrompt.Create(question.Value, sources), new ChatOptions { Temperature = 0 }, cancellationToken);

        return AnswerParser.Parse(response.Text, sources) is { } answer
            ? new AnswerResult.Found(answer with { Model = response.ModelId })
            : new AnswerResult.NotFound();
    }
}
