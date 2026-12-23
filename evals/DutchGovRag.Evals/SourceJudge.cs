using System.Text.Json;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Evals;

/// <summary>
/// Lets a language model check whether the cited articles support a sentence of an answer. <see cref="AnswerJudge"/>
/// sees what is missing; this judge sees what was made up or changed.
/// </summary>
internal sealed class SourceJudge(IChatClient chatClient)
{
    // In Dutch, like the texts to compare.
    private const string Instructions = """
        Je controleert of een zin uit een antwoord klopt met de wettekst waarnaar de zin verwijst. Je krijgt de wettekst, het hele antwoord als context en de zin.

        Geef:
        - quote: de woorden uit de wettekst die de zin het best onderbouwen, letterlijk overgenomen. Leeg als de wettekst er niets over zegt.
        - supported: true als alles wat de zin beweert uit de wettekst volgt, ook in andere woorden. False als de zin iets toevoegt, verandert of omkeert, zoals een termijn, bedrag, voorwaarde of onderwerp.

        De zin hoeft niet volledig te zijn. Gebruik alleen de wettekst, niet je eigen kennis.
        """;

    /// <summary>The quote comes first, so the model looks for evidence before it decides.</summary>
    private static readonly JsonElement Schema = JsonElement.Parse("""
        {
          "type": "object",
          "properties": { "quote": { "type": "string" }, "supported": { "type": "boolean" } },
          "required": [ "quote", "supported" ]
        }
        """);

    /// <summary>Checks every sentence of an answer against the articles that the sentence itself cites.</summary>
    /// <param name="question">The question that was answered.</param>
    /// <param name="answer">The whole answer.</param>
    /// <param name="sources">The text of every article that the answer cites, by its number in the answer.</param>
    /// <param name="cancellationToken">Stops the check.</param>
    public async Task<IReadOnlyList<SentenceCheck>> JudgeAsync(
        string question, string answer, IReadOnlyDictionary<int, string> sources, CancellationToken cancellationToken)
    {
        var checks = new List<SentenceCheck>();
        foreach (var sentence in AnswerSentences.Split(answer))
        {
            checks.Add(await JudgeSentenceAsync(question, answer, sentence, sources, cancellationToken));
        }

        return checks;
    }

    public async Task<SentenceCheck> JudgeSentenceAsync(
        string question, string answer, string sentence, IReadOnlyDictionary<int, string> sources, CancellationToken cancellationToken)
    {
        // A sentence without a citation, such as "Ja, dat mag.", may rest on any article of the answer.
        var cited = AnswerSentences.CitedNumbers(sentence) is { Count: > 0 } numbers ? numbers : [.. sources.Keys.Order()];
        var texts = cited.Select(number => $"[{number}] {sources[number]}");

        var response = await chatClient.GetResponseAsync(
            [
                new ChatMessage(ChatRole.System, Instructions),
                new ChatMessage(ChatRole.User,
                    $"Wettekst:\n\n{string.Join("\n\n", texts)}\n\nVraag: {question}\n\nAntwoord: {answer}\n\nZin: {sentence}"),
            ],
            // The same sentence should get the same check on every run.
            new ChatOptions { Temperature = 0, ResponseFormat = ChatResponseFormat.ForJsonSchema(Schema) },
            cancellationToken);

        // The schema asks for this, but not every provider enforces it.
        return JsonSerializer.Deserialize<Reply>(response.Text, JsonSerializerOptions.Web) is { Supported: { } supported } reply
            ? new SentenceCheck(sentence, reply.Quote ?? "", supported)
            : throw new InvalidDataException($"The judge did not check '{sentence}': {response.Text}");
    }

    private sealed record Reply(string? Quote, bool? Supported);
}

/// <param name="Sentence">A sentence of the answer.</param>
/// <param name="Quote">The words of the law that support it best, according to the judge.</param>
/// <param name="Supported">Whether everything that the sentence says follows from the articles that it cites.</param>
internal sealed record SentenceCheck(string Sentence, string Quote, bool Supported);
