using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.SearchQuestions;

/// <summary>
/// Lets the language model write questions in plain language for every chunk that has none. A law uses other words than
/// the people who ask about it, and a question looks more like another question than like a law (ADR 23).
/// </summary>
public sealed class WriteSearchQuestionsHandler(
    ISearchQuestionStore store,
    IChatClient chatClient,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator)
{
    /// <summary>Does the chunks one after the other. A result comes as soon as its chunk is stored, because all of them can take hours.</summary>
    public async IAsyncEnumerable<WriteSearchQuestionsResult> HandleAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var chunks = await store.GetChunksWithoutQuestionsAsync(cancellationToken);

        for (var index = 0; index < chunks.Count; index++)
        {
            var chunk = chunks[index];
            var reply = await chatClient.GetResponseAsync(
                SearchQuestionPrompt.Create(chunk.Text), SearchQuestionPrompt.CreateOptions(), cancellationToken);

            var questions = SearchQuestionPrompt.ParseReply(reply.Text);
            if (questions.Count == 0)
            {
                yield return new WriteSearchQuestionsResult.WithoutUsableReply(chunk.Id);
                continue;
            }

            var embeddings = await embeddingGenerator.GenerateAsync(questions, cancellationToken: cancellationToken);
            await store.AddAsync(
                chunk.Id, [.. questions.Zip(embeddings, (question, embedding) => new EmbeddedQuestion(question, embedding.Vector))], cancellationToken);

            yield return new WriteSearchQuestionsResult.Written(ChunksLeft: chunks.Count - index - 1);
        }
    }
}
