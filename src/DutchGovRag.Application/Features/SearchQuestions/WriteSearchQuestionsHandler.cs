using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.SearchQuestions;

/// <summary>
/// Lets the language model write questions in plain language for the next chunk that has none. A law uses other words than
/// the people who ask about it, and a question looks more like another question than like a law (ADR 23).
/// </summary>
public sealed class WriteSearchQuestionsHandler(
    ISearchQuestionStore store,
    IChatClient chatClient,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator)
{
    /// <summary>One chunk per call, because all of them can take hours and an import can replace them in the meantime.</summary>
    /// <param name="skip">The ids of chunks to leave out, because writing questions for them went wrong before.</param>
    /// <param name="cancellationToken">Stops the writing.</param>
    public async Task<WriteSearchQuestionsResult> HandleAsync(IReadOnlySet<long> skip, CancellationToken cancellationToken)
    {
        var chunk = await store.FindChunkWithoutQuestionsAsync(skip, cancellationToken);
        if (chunk is null)
        {
            return new WriteSearchQuestionsResult.NothingToWrite();
        }

        try
        {
            return await WriteAsync(chunk, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The caller has to know which chunk it was. Otherwise one difficult text would keep all others waiting.
            return new WriteSearchQuestionsResult.Failed(chunk.Id, exception);
        }
    }

    private async Task<WriteSearchQuestionsResult> WriteAsync(ChunkWithoutQuestions chunk, CancellationToken cancellationToken)
    {
        var reply = await chatClient.GetResponseAsync(
            SearchQuestionPrompt.Create(chunk.Text), SearchQuestionPrompt.CreateOptions(), cancellationToken);

        var questions = SearchQuestionPrompt.ParseReply(reply.Text);
        if (questions.Count == 0)
        {
            return new WriteSearchQuestionsResult.WithoutUsableReply(chunk.Id);
        }

        var embeddings = await embeddingGenerator.GenerateAsync(questions, cancellationToken: cancellationToken);
        await store.AddAsync(
            chunk.Id, [.. questions.Zip(embeddings, (question, embedding) => new EmbeddedQuestion(question, embedding.Vector))], cancellationToken);

        return new WriteSearchQuestionsResult.Written(await store.CountChunksWithoutQuestionsAsync(cancellationToken));
    }
}
