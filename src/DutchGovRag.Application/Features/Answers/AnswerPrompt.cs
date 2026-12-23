using DutchGovRag.Application.Features.Import;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Answers;

/// <summary>The instructions for the language model. In Dutch, because the sources and answers are Dutch.</summary>
internal static class AnswerPrompt
{
    /// <summary>What the model replies when the sources do not contain the answer.</summary>
    public const string Unknown = "ONBEKEND";

    private const string Instructions = $"""
        Je beantwoordt vragen over Nederlandse wetten.

        Regels:
        - Gebruik alleen de genummerde bronnen in het bericht, nooit je eigen kennis.
        - Zet achter elke bewering het nummer van de bron tussen blokhaken, bijvoorbeeld [1].
        - Staat het antwoord niet in de bronnen? Antwoord dan alleen met het woord {Unknown}.
        - Antwoord in het Nederlands, in hoogstens vijf korte zinnen en begrijpelijke taal, zonder opmaak.
        - Neem termijnen, bedragen en uitzonderingen precies over.
        """;

    public static IReadOnlyList<ChatMessage> Create(string question, IReadOnlyList<DocumentChunk> sources)
    {
        var numbered = sources.Select((source, index) => $"[{index + 1}] {source.Text}");

        return
        [
            new ChatMessage(ChatRole.System, Instructions),
            new ChatMessage(ChatRole.User, $"Bronnen:\n\n{string.Join("\n\n", numbered)}\n\nVraag: {question}"),
        ];
    }
}
