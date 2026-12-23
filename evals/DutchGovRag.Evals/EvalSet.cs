using System.Text.Json;

namespace DutchGovRag.Evals;

/// <summary>The fixed set of questions, from <c>questions.json</c>.</summary>
/// <param name="Laws">BWB ids of the laws that the assistant must know, and no others.</param>
/// <param name="Questions">Written from the text of these laws, before looking at what the assistant finds.</param>
public sealed record EvalSet(IReadOnlyList<string> Laws, IReadOnlyList<EvalQuestion> Questions)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static EvalSet Load()
    {
        using var stream = typeof(EvalSet).Assembly.GetManifestResourceStream("questions.json")!;

        return JsonSerializer.Deserialize<EvalSet>(stream, Options)!;
    }
}

/// <param name="Id">Short name for the report.</param>
/// <param name="Question">In the words of a citizen, not those of the law.</param>
/// <param name="ExpectedPoints">
/// What a good answer says, the core first. Each point can be checked on its own. Empty when the laws do not answer the question.
/// </param>
/// <param name="Articles">Citations of the articles that are all needed for the answer; empty when there is no answer.</param>
public sealed record EvalQuestion(string Id, string Question, IReadOnlyList<string> ExpectedPoints, IReadOnlyList<string> Articles)
{
    /// <summary>False for a question to which "I do not know" is the right answer.</summary>
    public bool IsAnswerable => ExpectedPoints.Count > 0;
}
