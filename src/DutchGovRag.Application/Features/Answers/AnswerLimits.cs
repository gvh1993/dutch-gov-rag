namespace DutchGovRag.Application.Features.Answers;

/// <summary>How much one user may ask of the language model, under <c>RateLimits</c> in the settings.</summary>
public sealed class AnswerLimits
{
    /// <summary>
    /// Answers that are being written at the same time. An answer keeps the language model busy for seconds or longer,
    /// so the number of requests per minute says little about the load.
    /// </summary>
    public int AnswersAtOnce { get; init; } = 1;
}
