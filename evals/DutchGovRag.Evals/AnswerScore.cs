namespace DutchGovRag.Evals;

/// <summary>The result of one question.</summary>
/// <param name="Question">The question.</param>
/// <param name="Answer">What the assistant replied.</param>
/// <param name="Verdict">What the judge observed, or null when no judge was needed; see <see cref="NeedsJudge"/>.</param>
internal sealed record AnswerScore(EvalQuestion Question, AssistantAnswer Answer, Verdict? Verdict)
{
    /// <summary>
    /// Only an answer to a question that has an answer needs a judge. In the other cases it is certain: the assistant
    /// should say that it does not know when the laws do not contain the answer, and only then.
    /// </summary>
    public static bool NeedsJudge(EvalQuestion question, AssistantAnswer answer) => question.IsAnswerable && answer.Found;

    /// <summary>The check of every sentence against its sources; empty when the assistant did not answer.</summary>
    public IReadOnlyList<SentenceCheck> Sentences { get; init; } = [];

    /// <summary>
    /// True when the sources support every sentence. Separate from the grade: that only shows what is missing, so a
    /// complete answer with a made-up time limit is still <see cref="Grade.Correct"/>.
    /// </summary>
    public bool IsSupported => Sentences.Count > 0 && Sentences.All(sentence => sentence.Supported);

    public Grade Grade => Verdict?.Grade ?? (Question.IsAnswerable == Answer.Found ? Grade.Correct : Grade.Wrong);

    /// <summary>True when the answer refers to every article that it needs. Without that, an answer can still be right by luck.</summary>
    public bool CitesNeededArticles =>
        Question.Articles.All(article => Answer.Sources.Any(source => source.Citation == article));
}
