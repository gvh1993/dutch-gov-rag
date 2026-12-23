namespace DutchGovRag.Application.Features.Answers;

/// <summary>What came out of a question. Every host decides how to show it.</summary>
public abstract record AnswerResult
{
    private AnswerResult()
    {
    }

    public sealed record Found(Answer Answer) : AnswerResult;

    /// <summary>The sources of this reader do not answer the question.</summary>
    public sealed record NotFound : AnswerResult;

    /// <summary>The model is still writing an earlier answer for this reader.</summary>
    public sealed record Busy : AnswerResult;
}
