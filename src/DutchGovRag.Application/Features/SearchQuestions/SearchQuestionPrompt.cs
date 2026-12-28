using System.Text.Json;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.SearchQuestions;

/// <summary>Asks the language model for questions that a text answers, and reads its reply.</summary>
internal static class SearchQuestionPrompt
{
    private const string Instructions = """
        Je helpt burgers om het juiste artikel in een Nederlandse wet te vinden.
        Schrijf vijf korte vragen die een burger zonder juridische kennis zou stellen en die deze tekst beantwoordt.
        - Gebruik gewone woorden in plaats van de juridische termen uit de tekst.
        - Laat de vragen over verschillende onderdelen van de tekst gaan, de belangrijkste eerst.
        - Noem geen artikelnummers.
        """;

    private static readonly JsonElement Schema = JsonElement.Parse("""
        {
          "type": "object",
          "properties": { "questions": { "type": "array", "items": { "type": "string" }, "minItems": 5, "maxItems": 5 } },
          "required": [ "questions" ]
        }
        """);

    /// <summary>Also refuses a reply in which the questions are missing or null.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static IReadOnlyList<ChatMessage> Create(string text) =>
    [
        new ChatMessage(ChatRole.System, Instructions),
        new ChatMessage(ChatRole.User, text),
    ];

    public static ChatOptions CreateOptions() => new()
    {
        Temperature = 0,
        // Five short questions take about 150 tokens.
        MaxOutputTokens = 500,
        ResponseFormat = ChatResponseFormat.ForJsonSchema(Schema),
    };

    /// <summary>Gets the questions. Empty when the reply does not have the form that was asked for.</summary>
    public static IReadOnlyList<string> ParseReply(string reply)
    {
        try
        {
            var questions = JsonSerializer.Deserialize<Reply>(reply, JsonOptions)?.Questions ?? [];

            return [.. questions.Where(question => !string.IsNullOrWhiteSpace(question))];
        }
        catch (JsonException)
        {
            // For example a reply that was cut off.
            return [];
        }
    }

    private sealed record Reply(IReadOnlyList<string> Questions);
}
