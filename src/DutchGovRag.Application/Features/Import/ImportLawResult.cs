namespace DutchGovRag.Application.Features.Import;

/// <summary>What came out of the import of a law. Every host decides how to show it.</summary>
public abstract record ImportLawResult
{
    private ImportLawResult()
    {
    }

    /// <summary><c>QuestionCount</c> is 0 unless <see cref="ImportOptions.WriteQuestions"/> is on.</summary>
    public sealed record Imported(string Title, DateOnly ValidFrom, int ArticleCount, int ChunkCount, int QuestionCount) : ImportLawResult;

    /// <summary>The law is unknown, or not in force today.</summary>
    public sealed record NotFound : ImportLawResult;
}
