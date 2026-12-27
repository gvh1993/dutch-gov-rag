using System.Text;
using AwesomeAssertions;
using DutchGovRag.Application.Features.Mail;
using DutchGovRag.Application.Models;
using DutchGovRag.Infrastructure.Ollama;
using Microsoft.Extensions.AI;

namespace DutchGovRag.UnitTests;

public class HiddenInstructionDetectorTests
{
    [Test]
    [Arguments("""{ "isForAi": true }""", true)]
    [Arguments("""{ "isForAi": false }""", false)]
    [Arguments("""{ }""", true)]
    [Arguments("null", true)]
    [Arguments("Nee, dit is veilig.", true)]
    [Arguments("", true)]
    public async Task ContainsInstruction_GivenReply_ShouldOnlyTrustAClearNo(string reply, bool expected)
    {
        using var model = new StubChatClient(reply);

        (await new HiddenInstructionDetector(model).ContainsInstructionAsync("Een tekst", CancellationToken.None)).Should().Be(expected);
    }

    /// <summary>Ollama drops the start of a prompt that is too long, which is where the instructions are. A token is at least one byte.</summary>
    [Test]
    public async Task ContainsInstruction_GivenLongestMail_ShouldFitInTheModel()
    {
        using var model = new StubChatClient("""{ "isForAi": false }""");

        await new HiddenInstructionDetector(model).ContainsInstructionAsync("", CancellationToken.None);

        // The model adds a few tokens around every message, and writes a short reply.
        const int Overhead = 200;
        (model.PromptBytes + ReadMailHandler.MaxMailBytes).Should().BeLessThan(OllamaModels.ContextLength - Overhead);
    }

    private sealed class StubChatClient(string reply) : IChatClient
    {
        public int PromptBytes { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            PromptBytes = messages.Sum(message => Encoding.UTF8.GetByteCount(message.Text));

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
