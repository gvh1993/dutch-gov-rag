using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Import;

/// <summary>
/// Lets a language model write questions that a chunk answers, in the words of a citizen. The law often uses other
/// words, so a question can be closer to such a question than to the text of the law. The questions are only used to
/// find a chunk; they are never shown and never part of an answer.
/// </summary>
public sealed class QuestionWriter(IChatClient chatClient)
{
    private const int MaxQuestions = 3;

    // No example questions: a model copies their subject. And never use questions from the evals here, because then the
    // evals would measure themselves.
    private const string Instructions = """
        Je krijgt een wetsartikel. Schrijf drie korte, verschillende vragen die een burger in gewone spreektaal zou stellen en die dit artikel beantwoordt. Gebruik geen juridische termen en noem geen artikelnummers. Zet elke vraag op een eigen regel, zonder nummer.
        """;

    /// <returns>At most three questions; fewer, or none, when the model does not follow the instructions.</returns>
    public async Task<IReadOnlyList<string>> WriteAsync(DocumentChunk chunk, CancellationToken cancellationToken)
    {
        var response = await chatClient.GetResponseAsync(
            [new ChatMessage(ChatRole.System, Instructions), new ChatMessage(ChatRole.User, chunk.Text)],
            new ChatOptions { Temperature = 0, MaxOutputTokens = 200 },
            cancellationToken);

        return Parse(response.Text);
    }

    /// <summary>Keeps the lines that are a question, without a number or bullet in front.</summary>
    internal static IReadOnlyList<string> Parse(string reply) =>
        [.. reply.Split('\n', StringSplitOptions.TrimEntries)
            .Where(line => line.EndsWith('?'))
            .Select(line => line.TrimStart('-', '*', '•', '.', ')', ' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9'))
            .Where(line => line.Length > 1)
            .Distinct()
            .Take(MaxQuestions)];
}
