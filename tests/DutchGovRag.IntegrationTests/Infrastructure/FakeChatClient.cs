using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>
/// Repeats the first source, with a citation, when the question starts with "Herhaal". Otherwise it does not know the
/// answer. When it must write a question for an article, that is always the same one. This tests everything around the language model, not the quality of answers.
/// </summary>
internal sealed class FakeChatClient : IChatClient
{
    public const string Model = "fake-model";

    /// <summary>Shares no word with the laws in the tests, so only this question can find an article.</summary>
    public const string WrittenQuestion = "Waarom krijst zo'n papegaai?";

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (FakeInstructionCheck.TryReply(messages) is { } check)
        {
            return Task.FromResult(check);
        }

        var prompt = messages.Last().Text;
        if (!prompt.StartsWith("Bronnen:", StringComparison.Ordinal))
        {
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, WrittenQuestion)));
        }

        var firstSource = prompt.Split("[1] ")[1].Split("\n\n")[1];
        var reply = prompt.Contains("Vraag: Herhaal", StringComparison.Ordinal) ? $"{firstSource} [1]" : "ONBEKEND";

        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)) { ModelId = Model });
    }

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
