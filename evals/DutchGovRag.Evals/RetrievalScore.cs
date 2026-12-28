namespace DutchGovRag.Evals;

/// <summary>How well search did on one question.</summary>
/// <param name="Question">The question, which has at least one expected article.</param>
/// <param name="SourceCount">The number of texts that the assistant gives to the language model.</param>
/// <param name="Ranks">The position of each expected article in the results, starting at 1; null when it was not found.</param>
internal sealed record RetrievalScore(EvalQuestion Question, int SourceCount, IReadOnlyList<int?> Ranks)
{
    /// <summary>How far to look for an article: the most results that the API returns.</summary>
    public const int SearchLimit = 20;

    /// <summary>True when the language model gets every article that it needs.</summary>
    public bool IsComplete => Ranks.All(rank => rank <= SourceCount);

    /// <summary>1 when the best expected article comes first, 1/2 when it comes second, and 0 when none is found.</summary>
    public double ReciprocalRank => Ranks.Min() is { } best ? 1.0 / best : 0;

    public static RetrievalScore Create(EvalQuestion question, int sourceCount, IReadOnlyList<string> citations) =>
        new(question, sourceCount, [.. question.Articles.Select(article => Rank(article, citations))]);

    private static int? Rank(string article, IReadOnlyList<string> citations)
    {
        var index = citations.Index().Where(item => item.Item == article).Select(item => (int?)item.Index).FirstOrDefault();

        return index + 1;
    }
}
