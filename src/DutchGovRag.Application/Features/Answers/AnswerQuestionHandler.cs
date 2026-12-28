using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Application.Features.SearchQuestions;
using DutchGovRag.Application.Models;
using DutchGovRag.Domain.Questions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace DutchGovRag.Application.Features.Answers;

/// <summary>Answers a question from what the reader may see: finds the closest chunks and lets a language model use only those.</summary>
public sealed class AnswerQuestionHandler(
    SearchLawsHandler search, IChatClient chatClient, ModelLimiter limiter, IOptions<SearchQuestionSettings> searchQuestions)
{
    /// <summary>More texts make the model slower, and gave no better answers without the search questions (ADR 23).</summary>
    private const int SourceCount = 5;

    /// <summary>With the search questions, the right article often comes in place 6 to 10.</summary>
    private const int SourceCountWithSearchQuestions = 10;

    /// <summary>
    /// In characters. Ten normal texts fit. It is for a law with very long paragraphs: when a prompt is too long for the
    /// model, Ollama silently drops the start, which is where the instructions are.
    /// </summary>
    private const int MaxSourceLength = 22_000;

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

        var sources = TakeWhatFits(results);

        // Temperature 0: the most likely answer, not a creative one.
        var response = await chatClient.GetResponseAsync(
            AnswerPrompt.Create(question.Value, sources), new ChatOptions { Temperature = 0 }, cancellationToken);

        return AnswerParser.Parse(response.Text, sources) is { } answer
            ? new AnswerResult.Found(answer with { Model = response.ModelId })
            : new AnswerResult.NotFound();
    }

    /// <summary>Takes the closest texts until the next one is too much. Always takes the first one.</summary>
    private static List<DocumentChunk> TakeWhatFits(IReadOnlyList<SearchResult> results)
    {
        var sources = new List<DocumentChunk>();
        var length = 0;
        foreach (var chunk in results.Select(result => result.Chunk))
        {
            length += chunk.Text.Length;
            if (sources.Count > 0 && length > MaxSourceLength)
            {
                break;
            }

            sources.Add(chunk);
        }

        return sources;
    }
}
