using DutchGovRag.Application.Features.Search;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Answers;

/// <summary>Answers a question from what the reader may see: finds the closest chunks and lets a language model use only those.</summary>
public sealed class AnswerQuestionHandler(SearchLawsHandler search, IChatClient chatClient)
{
    /// <summary>More chunks raise the chance that the right article is included, but make the model slower.</summary>
    private const int SourceCount = 5;

    /// <returns>The answer, or null when the sources of this reader do not answer the question.</returns>
    public async Task<Answer?> HandleAsync(string question, Reader reader, CancellationToken cancellationToken)
    {
        var results = await search.HandleAsync(question, reader, SourceCount, cancellationToken);
        if (results.Count == 0)
        {
            return null;
        }

        var sources = results.Select(result => result.Chunk).ToList();

        // Temperature 0: the most likely answer, not a creative one.
        var response = await chatClient.GetResponseAsync(
            AnswerPrompt.Create(question, sources), new ChatOptions { Temperature = 0 }, cancellationToken);

        return AnswerParser.Parse(response.Text, sources) is { } answer ? answer with { Model = response.ModelId } : null;
    }
}
