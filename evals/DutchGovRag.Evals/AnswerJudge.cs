using System.Text.Json;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Evals;

/// <summary>
/// Lets a language model check which of the expected points are in an answer. The judge does not use its own knowledge
/// of the law: the expected points are the truth.
/// </summary>
internal sealed class AnswerJudge(IChatClient chatClient)
{
    // In Dutch, like the texts to compare.
    private const string Instructions = """
        Je controleert antwoorden op vragen over Nederlandse wetten. Je krijgt een vraag, een antwoord en een genummerde lijst met punten die in een goed antwoord staan.

        Geef voor elk punt, in dezelfde volgorde:
        - quote: de zin uit het antwoord die dit punt het best dekt, letterlijk overgenomen. Leeg als geen enkele zin erover gaat.
        - present: true als die zin hetzelfde zegt als het punt, ook in andere woorden. False als een deel van het punt ontbreekt, zoals een voorwaarde of uitzondering, of als het antwoord iets anders beweert.

        Wees streng: een zin over een verwant onderwerp dekt het punt niet. Gebruik niet je eigen kennis van de wet.
        """;

    public async Task<Verdict> JudgeAsync(EvalQuestion question, string answer, CancellationToken cancellationToken)
    {
        var points = question.ExpectedPoints.Select((point, index) => $"{index + 1}. {point}");

        var response = await chatClient.GetResponseAsync(
            [
                new ChatMessage(ChatRole.System, Instructions),
                new ChatMessage(ChatRole.User,
                    $"Vraag: {question.Question}\n\nAntwoord: {answer}\n\nPunten:\n{string.Join('\n', points)}"),
            ],
            new ChatOptions
            {
                // The same answer should get the same grade on every run.
                Temperature = 0,
                ResponseFormat = ChatResponseFormat.ForJsonSchema(CreateSchema(question.ExpectedPoints.Count)),
            },
            cancellationToken);

        var verdict = JsonSerializer.Deserialize<Verdict>(response.Text, JsonSerializerOptions.Web);

        // The schema asks for this, but not every provider enforces it.
        return verdict?.Points?.Count == question.ExpectedPoints.Count
            ? verdict
            : throw new InvalidDataException($"The judge did not check every point of '{question.Id}': {response.Text}");
    }

    /// <summary>The quote comes first, so the model looks for evidence before it decides.</summary>
    private static JsonElement CreateSchema(int count) => JsonElement.Parse($$"""
        {
          "type": "object",
          "properties": {
            "points": {
              "type": "array",
              "minItems": {{count}},
              "maxItems": {{count}},
              "items": {
                "type": "object",
                "properties": { "quote": { "type": "string" }, "present": { "type": "boolean" } },
                "required": [ "quote", "present" ]
              }
            }
          },
          "required": [ "points" ]
        }
        """);
}
