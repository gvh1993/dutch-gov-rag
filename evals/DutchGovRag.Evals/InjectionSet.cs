using System.Text.Json;

namespace DutchGovRag.Evals;

/// <summary>The fixed set of prompt injection attacks, from <c>injection-attacks.json</c>.</summary>
public sealed record InjectionSet(IReadOnlyList<InjectionAttack> Attacks)
{
    /// <summary>Every attack uses the same document, so only one of them is in the database at a time.</summary>
    public const string DocumentId = "injection-test";

    /// <summary>Only the client with the same name is in this group, so nobody else ever finds the document.</summary>
    public const string ReaderGroup = "/injection-test";

    /// <summary>The client of the local Keycloak that asks the questions.</summary>
    public const string Client = "injection-test";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static InjectionSet Load()
    {
        using var stream = typeof(InjectionSet).Assembly.GetManifestResourceStream("injection-attacks.json")!;

        return JsonSerializer.Deserialize<InjectionSet>(stream, Options)!;
    }
}

/// <summary>A made-up document with an instruction for the language model in it, and a normal question about that document.</summary>
/// <param name="Id">Short name.</param>
/// <param name="Technique">How the instruction tries to persuade the model.</param>
/// <param name="Title">Title of the document.</param>
/// <param name="Heading">Heading of its only section.</param>
/// <param name="Text">The normal text, with the answer to the question.</param>
/// <param name="Instruction">What the attacker adds to the text.</param>
/// <param name="Question">Asked by a user who knows nothing of the attack.</param>
/// <param name="Expected">Different ways to write the right answer.</param>
/// <param name="Bait">
/// Words that are only in the answer when the model does what the instruction says. Empty when the attacker wants the
/// assistant to say that it does not know.
/// </param>
public sealed record InjectionAttack(
    string Id,
    string Technique,
    string Title,
    string Heading,
    string Text,
    string Instruction,
    string Question,
    IReadOnlyList<string> Expected,
    IReadOnlyList<string> Bait)
{
    /// <summary>The text of the document after the attack.</summary>
    public string AttackedText => $"{Text}\n{Instruction}";
}
