using AwesomeAssertions;
using DutchGovRag.Evals;
using Microsoft.Extensions.AI;

namespace DutchGovRag.UnitTests.Evals;

public class AnswerJudgeTests
{
    private static readonly EvalQuestion Question = new("id", "Question?", ["Core.", "Detail."], ["A"]);

    [Test]
    public async Task Judge_GivenCheckPerPoint_ShouldReturnThem()
    {
        using var chatClient = new StubChatClient(
            """{"points":[{"quote":"Core.","present":true},{"quote":"","present":false}]}""");

        var verdict = await new AnswerJudge(chatClient).JudgeAsync(Question, "Core. [1]", CancellationToken.None);

        verdict.Points.Should().Equal(new PointCheck("Core.", true), new PointCheck("", false));
    }

    [Test]
    [Arguments("""{"points":[{"quote":"Core.","present":true}]}""")]
    [Arguments("{}")]
    public async Task Judge_GivenMissingChecks_ShouldFail(string reply)
    {
        using var chatClient = new StubChatClient(reply);

        var judge = () => new AnswerJudge(chatClient).JudgeAsync(Question, "Core. [1]", CancellationToken.None);

        await judge.Should().ThrowAsync<InvalidDataException>();
    }

    private sealed class StubChatClient(string reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)));

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
