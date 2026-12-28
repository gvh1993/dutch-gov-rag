using AwesomeAssertions;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Application.Features.SearchQuestions;
using DutchGovRag.Application.Models;
using DutchGovRag.Domain.Questions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace DutchGovRag.UnitTests.Answers;

public class AnswerQuestionHandlerTests
{
    /// <summary>For example before the first import. Without a source, the model could only answer from its own memory.</summary>
    [Test]
    public async Task Handle_GivenNothingFound_ShouldNotAskTheModel()
    {
        var model = new RecordingChatClient();

        var result = await AnswerAsync(new StubSearch(textLength: 100, count: 0), model);

        result.Should().BeOfType<AnswerResult.NotFound>();
        model.Prompt.Should().BeNull();
    }

    [Test]
    [Arguments(false, 5)]
    [Arguments(true, 10)]
    public async Task Handle_GivenSearchQuestionsOnOrOff_ShouldGiveTheModelThatManyTexts(bool useSearchQuestions, int expected)
    {
        var model = new RecordingChatClient();

        await AnswerAsync(new StubSearch(textLength: 2000, count: 20), model, useSearchQuestions);

        CountTexts(model.Prompt!).Should().Be(expected);
    }

    /// <summary>Otherwise the start of the prompt, with the instructions, does not reach the model.</summary>
    [Test]
    [Arguments(6000, 3)]
    [Arguments(30_000, 1)]
    public async Task Handle_GivenVeryLongTexts_ShouldGiveTheModelOnlyTheClosestThatFit(int textLength, int expected)
    {
        var model = new RecordingChatClient();

        await AnswerAsync(new StubSearch(textLength, count: 20), model, useSearchQuestions: true);

        CountTexts(model.Prompt!).Should().Be(expected);
        model.Prompt.Should().Contain("Tekst 1.");
    }

    private static int CountTexts(string prompt) => Enumerable.Range(1, 20).Count(number => prompt.Contains($"Tekst {number}."));

    private static async Task<AnswerResult> AnswerAsync(StubSearch chunkSearch, IChatClient model, bool useSearchQuestions = false)
    {
        using var limiter = new ModelLimiter(Options.Create(new ModelLimits()));
        using var embeddings = new SameEmbeddingGenerator();
        var search = new SearchLawsHandler(embeddings, chunkSearch);
        var settings = Options.Create(new SearchQuestionSettings { Enabled = useSearchQuestions });
        var handler = new AnswerQuestionHandler(search, model, limiter, settings);

        return await handler.HandleAsync(new Question("Mag dit?"), new Reader("id", []), CancellationToken.None);
    }

    private sealed class StubSearch(int textLength, int count) : IChunkSearch
    {
        public Task<IReadOnlyList<SearchResult>> FindNearestAsync(
            ReadOnlyMemory<float> embedding, Reader reader, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SearchResult>>(
            [
                .. Enumerable.Range(1, Math.Min(count, limit)).Select(number => new SearchResult(
                    new DocumentChunk($"Wet, Artikel {number}", $"Tekst {number}.".PadRight(textLength, 'x'), new Uri("https://example.com")), 0.5)),
            ]);

        public Task<IReadOnlyList<DocumentChunk>> FindByCitationAsync(string citation, Reader reader, CancellationToken cancellationToken) =>
            throw new NotSupportedException("An answer only searches.");
    }

    private sealed class RecordingChatClient : IChatClient
    {
        public string? Prompt { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Prompt = string.Concat(messages.Select(message => message.Text));

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "Ja [1].")));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("An answer comes in one piece.");

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private sealed class SameEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(values.Select(_ => new Embedding<float>(new float[1]))));

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
