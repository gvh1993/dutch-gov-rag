namespace DutchGovRag.Application.Features.Answers;

/// <summary>How an answer is written, under <c>Answers</c> in the settings.</summary>
public sealed class AnswerSettings
{
    /// <summary>More does not fit in the context of the language model when all of them are long.</summary>
    public const int MaxSourceCount = 10;

    /// <summary>
    /// The number of chunks that the language model gets for one answer. More makes it slower, and only gave better
    /// answers together with the written search questions (ADR 23).
    /// </summary>
    public int SourceCount { get; init; } = 5;
}
