namespace DutchGovRag.Application.Features.SearchQuestions;

/// <summary>What came out of writing questions for the next chunk. Every host decides how to show it.</summary>
public abstract record WriteSearchQuestionsResult
{
    private WriteSearchQuestionsResult()
    {
    }

    /// <summary>Every chunk has questions, except those that had to be skipped.</summary>
    public sealed record NothingToWrite : WriteSearchQuestionsResult;

    /// <param name="ChunksLeft">How many chunks still have no questions.</param>
    public sealed record Written(int ChunksLeft) : WriteSearchQuestionsResult;

    /// <summary>The model did not reply with questions, so the chunk still has none.</summary>
    public sealed record WithoutUsableReply(long ChunkId) : WriteSearchQuestionsResult;

    /// <summary>For example because the model took too long, so the chunk still has no questions.</summary>
    public sealed record Failed(long ChunkId, Exception Exception) : WriteSearchQuestionsResult;
}
