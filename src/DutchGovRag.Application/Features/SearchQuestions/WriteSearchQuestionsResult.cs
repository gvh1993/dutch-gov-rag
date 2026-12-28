namespace DutchGovRag.Application.Features.SearchQuestions;

/// <summary>What came out of writing questions for one chunk. Every host decides how to show it.</summary>
public abstract record WriteSearchQuestionsResult
{
    private WriteSearchQuestionsResult()
    {
    }

    /// <param name="ChunksLeft">How many chunks still have to be done.</param>
    public sealed record Written(int ChunksLeft) : WriteSearchQuestionsResult;

    /// <summary>The model did not reply with questions, so the chunk still has none.</summary>
    public sealed record WithoutUsableReply(long ChunkId) : WriteSearchQuestionsResult;
}
