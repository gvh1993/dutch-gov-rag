using AwesomeAssertions;
using DutchGovRag.Application;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Application.Models;
using DutchGovRag.Domain.Questions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DutchGovRag.UnitTests.Answers;

public class AnswerQuestionHandlerTests
{
    /// <summary>For example before the first import. Without a source, the model could only answer from its own memory.</summary>
    [Test]
    public async Task Handle_GivenNothingFound_ShouldNotAskTheModel()
    {
        var result = await AnswerAsync(new EmptySearch(), new AnswerSettings());

        result.Should().BeOfType<AnswerResult.NotFound>();
    }

    [Test]
    public async Task Handle_GivenASourceCount_ShouldSearchForThatManyChunks()
    {
        var search = new EmptySearch();

        await AnswerAsync(search, new AnswerSettings { SourceCount = 7 });

        search.Limit.Should().Be(7);
    }

    [Test]
    [Arguments("0")]
    [Arguments("11")]
    public void Settings_GivenASourceCountThatIsNotPossible_ShouldBeRefused(string sourceCount)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Answers:SourceCount"] = sourceCount })
            .Build();
        using var services = new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .AddApplication()
            .BuildServiceProvider();

        var read = () => services.GetRequiredService<IOptions<AnswerSettings>>().Value;

        read.Should().Throw<OptionsValidationException>().WithMessage("*Answers:SourceCount must be 1 to 10*");
    }

    private static async Task<AnswerResult> AnswerAsync(EmptySearch chunkSearch, AnswerSettings settings)
    {
        using var limiter = new ModelLimiter(Options.Create(new ModelLimits()));
        using var embeddings = new SameEmbeddingGenerator();
        var search = new SearchLawsHandler(embeddings, chunkSearch);
        var handler = new AnswerQuestionHandler(search, chatClient: null!, limiter, Options.Create(settings));

        return await handler.HandleAsync(new Question("Mag dit?"), new Reader("id", []), CancellationToken.None);
    }

    private sealed class EmptySearch : IChunkSearch
    {
        public int? Limit { get; private set; }

        public Task<IReadOnlyList<SearchResult>> FindNearestAsync(
            ReadOnlyMemory<float> embedding, Reader reader, int limit, CancellationToken cancellationToken)
        {
            Limit = limit;
            return Task.FromResult<IReadOnlyList<SearchResult>>([]);
        }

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
