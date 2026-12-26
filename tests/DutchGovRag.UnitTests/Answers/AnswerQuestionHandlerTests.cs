using AwesomeAssertions;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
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
        using var limiter = new ModelLimiter(Options.Create(new ModelLimits()));
        using var embeddings = new SameEmbeddingGenerator();
        var search = new SearchLawsHandler(embeddings, new EmptySearch());
        var handler = new AnswerQuestionHandler(search, chatClient: null!, limiter);

        var result = await handler.HandleAsync(new Question("Mag dit?"), new Reader("id", []), CancellationToken.None);

        result.Should().BeOfType<AnswerResult.NotFound>();
    }

    private sealed class EmptySearch : IChunkSearch
    {
        public Task<IReadOnlyList<SearchResult>> FindNearestAsync(
            ReadOnlyMemory<float> embedding, Reader reader, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SearchResult>>([]);

        public Task<IReadOnlyList<DocumentChunk>> FindByCitationAsync(string citation, Reader reader, CancellationToken cancellationToken) =>
            throw new NotSupportedException("An answer only searches.");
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
