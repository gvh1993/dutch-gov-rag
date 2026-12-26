namespace DutchGovRag.Evals;

/// <summary>With what the answers were made. Without this, the scores of two models cannot be compared.</summary>
/// <param name="Model">The model that wrote the answers, or read the mails.</param>
/// <param name="MedianTime">Median time per answer or mail. Not the average: the first one includes loading the model.</param>
internal sealed record AnswerRun(string Model, TimeSpan MedianTime)
{
    public static TimeSpan Median(IReadOnlyCollection<TimeSpan> times)
    {
        var sorted = times.Order().ToList();

        return (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
    }
}
