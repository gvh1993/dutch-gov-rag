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

        results.Should().Equal(new WriteSearchQuestionsResult.WithoutUsableReply(ChunkId: 1), new WriteSearchQuestionsResult.Written(ChunksLeft: 1));
        _store.Added.Should().Equal((2, "21", 21f));
    }

    [Test]
    public async Task Handle_GivenModelThatFails_ShouldSayForWhichChunk()
    {
        var results = await WriteAsync(text => text == "Eerste tekst" ? throw new TimeoutException() : """{ "questions": ["21"] }""");

        results[0].Should().BeOfType<WriteSearchQuestionsResult.Failed>().Which.ChunkId.Should().Be(1);
        _store.Added.Should().Equal((2, "21", 21f));
    }

    /// <summary>The ids of the chunks change with an import, so a list from before it would only give work for nothing.</summary>
    [Test]
    public async Task Handle_GivenImportInTheMeantime_ShouldGoOnWithTheNewChunks()
    {
        var results = await WriteAsync(text =>
        {
            if (text == "Eerste tekst")
            {
                _store.Chunks.RemoveAll(chunk => chunk.Id == 2);
                _store.Chunks.Add(new ChunkWithoutQuestions(3, "Nieuwe tekst"));
            }

            return """{ "questions": ["1"] }""";
        });

        results.Should().HaveCount(2);
        _store.Added.Select(question => question.ChunkId).Should().Equal(1, 3);
    }

    /// <summary>Writes until there is nothing left, and skips a chunk after it went wrong once.</summary>
    private async Task<List<WriteSearchQuestionsResult>> WriteAsync(Func<string, string> reply)
    {
        var handler = new WriteSearchQuestionsHandler(_store, new StubChatClient(reply), new NumberEmbeddingGenerator());
        var results = new List<WriteSearchQuestionsResult>();
        var skip = new HashSet<long>();
        while (await handler.HandleAsync(skip, CancellationToken.None) is var result and not WriteSearchQuestionsResult.NothingToWrite)
        {
            results.Add(result);
            switch (result)
            {
                case WriteSearchQuestionsResult.WithoutUsableReply chunk:
                    skip.Add(chunk.ChunkId);
                    break;
                case WriteSearchQuestionsResult.Failed chunk:
                    skip.Add(chunk.ChunkId);
                    break;
            }
        }

        return results;
    }

    private sealed class RecordingStore(params ChunkWithoutQuestions[] chunks) : ISearchQuestionStore
    {
        /// <summary>The chunks that have no questions yet.</summary>
        public List<ChunkWithoutQuestions> Chunks { get; } = [.. chunks];

        public List<(long ChunkId, string Text, float Embedding)> Added { get; } = [];

        public Task<ChunkWithoutQuestions?> FindChunkWithoutQuestionsAsync(IReadOnlySet<long> skip, CancellationToken cancellationToken) =>
            Task.FromResult(Chunks.FirstOrDefault(chunk => !skip.Contains(chunk.Id)));

        public Task<int> CountChunksWithoutQuestionsAsync(CancellationToken cancellationToken) => Task.FromResult(Chunks.Count);

        public Task AddAsync(long chunkId, IReadOnlyList<EmbeddedQuestion> questions, CancellationToken cancellationToken)
        {
            Added.AddRange(questions.Select(question => (chunkId, question.Text, question.Embedding.Span[0])));
            Chunks.RemoveAll(chunk => chunk.Id == chunkId);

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
