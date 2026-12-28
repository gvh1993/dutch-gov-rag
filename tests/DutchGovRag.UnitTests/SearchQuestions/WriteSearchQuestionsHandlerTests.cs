using System.Runtime.CompilerServices;
using AwesomeAssertions;
using DutchGovRag.Application.Features.SearchQuestions;
using DutchGovRag.UnitTests.Import;
using Microsoft.Extensions.AI;

namespace DutchGovRag.UnitTests.SearchQuestions;

public class WriteSearchQuestionsHandlerTests
{
    private readonly RecordingStore _store = new(new ChunkWithoutQuestions(1, "Eerste tekst"), new ChunkWithoutQuestions(2, "Tweede tekst"));

    [Test]
    public async Task Handle_GivenChunksWithoutQuestions_ShouldStoreEveryQuestionWithItsOwnEmbedding()
    {
        var results = await WriteAsync(text => text == "Eerste tekst" ? """{ "questions": ["11", "12"] }""" : """{ "questions": ["21"] }""");

        results.Should().Equal(new WriteSearchQuestionsResult.Written(ChunksLeft: 1), new WriteSearchQuestionsResult.Written(ChunksLeft: 0));
        _store.Added.Should().Equal((1, "11", 11f), (1, "12", 12f), (2, "21", 21f));
    }

    [Test]
    [Arguments("")]
    [Arguments("null")]
    [Arguments("Mag ik bezwaar maken?")]
    [Arguments("""{ "questions": ["Mag ik bezw""")]
    [Arguments("""{ "questions": null }""")]
    [Arguments("""{ "questions": [] }""")]
    [Arguments("""{ "questions": [" ", null] }""")]
    public async Task Handle_GivenReplyWithoutQuestions_ShouldSaySoAndGoOnWithTheNextChunk(string reply)
    {
        var results = await WriteAsync(text => text == "Eerste tekst" ? reply : """{ "questions": ["21"] }""");

        results.Should().Equal(new WriteSearchQuestionsResult.WithoutUsableReply(ChunkId: 1), new WriteSearchQuestionsResult.Written(ChunksLeft: 0));
        _store.Added.Should().Equal((2, "21", 21f));
    }

    private async Task<List<WriteSearchQuestionsResult>> WriteAsync(Func<string, string> reply)
    {
        var results = new List<WriteSearchQuestionsResult>();
        await foreach (var result in new WriteSearchQuestionsHandler(_store, new StubChatClient(reply), new NumberEmbeddingGenerator()).HandleAsync(CancellationToken.None))
        {
            results.Add(result);
        }

        return results;
    }

    private sealed class RecordingStore(params ChunkWithoutQuestions[] chunks) : ISearchQuestionStore
    {
        public List<(long ChunkId, string Text, float Embedding)> Added { get; } = [];

        public Task<IReadOnlyList<ChunkWithoutQuestions>> GetChunksWithoutQuestionsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ChunkWithoutQuestions>>(chunks);

        public Task AddAsync(long chunkId, IReadOnlyList<EmbeddedQuestion> questions, CancellationToken cancellationToken)
        {
            Added.AddRange(questions.Select(question => (chunkId, question.Text, question.Embedding.Span[0])));

            return Task.CompletedTask;
        }
    }

    private sealed class StubChatClient(Func<string, string> reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply(messages.Last().Text))));

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var update in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates())
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
