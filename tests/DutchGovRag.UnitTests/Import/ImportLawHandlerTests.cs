using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using Microsoft.Extensions.AI;

namespace DutchGovRag.UnitTests.Import;

public class ImportLawHandlerTests
{
    private static readonly BwbId Id = new("BWBR0005537");

    [Test]
    public async Task Handle_GivenJustAfterMidnightInTheNetherlands_ShouldUseTheDutchDate()
    {
        var source = new StubLawSource(articleCount: 1);
        var time = new FixedTime(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero));

        await CreateHandler(source, new RecordingWriter(), time).HandleAsync(Id, CancellationToken.None);

        source.RequestedDate.Should().Be(new DateOnly(2027, 1, 1));
    }

    [Test]
    public async Task Handle_GivenSeveralBatches_ShouldKeepEveryChunkWithItsOwnEmbedding()
    {
        var writer = new RecordingWriter();

        await CreateHandler(new StubLawSource(articleCount: 40), writer, TimeProvider.System).HandleAsync(Id, CancellationToken.None);

        writer.Chunks.Select(chunk => (chunk.Chunk.Citation, chunk.Embedding.Span[0]))
            .Should().Equal(Enumerable.Range(1, 40).Select(number => ($"Testwet, Artikel {number}", (float)number)));
    }

    /// <summary>By default no questions are written, so a missing chat client is no problem.</summary>
    private static ImportLawHandler CreateHandler(ILawSource source, IChunkWriter writer, TimeProvider time) =>
        new(source, new ChunkIndexer(new IndexEmbeddingGenerator(), new QuestionWriter(chatClient: null!), writer, new ImportOptions()), time);

    private sealed class StubLawSource(int articleCount) : ILawSource
    {
        public DateOnly RequestedDate { get; private set; }

        public Task<Law?> GetInForceAsync(BwbId id, DateOnly date, CancellationToken cancellationToken)
        {
            RequestedDate = date;
            return Task.FromResult<Law?>(new Law(id, "Testwet", date,
                [.. Enumerable.Range(1, articleCount).Select(number =>
                    new Article($"Artikel {number}", null, [], [$"{number}"], new Uri("https://wetten.overheid.nl")))]));
        }
    }

    /// <summary>The "embedding" of a chunk is the number at its end.</summary>
    private sealed class IndexEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
    {
        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(
                values.Select(value => new Embedding<float>(new[] { float.Parse(value.Split('\n')[^1]) }))));

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private sealed class RecordingWriter : IChunkWriter
    {
        public IReadOnlyList<EmbeddedChunk> Chunks { get; private set; } = [];

        public Task ReplaceAsync(
            string documentId, IReadOnlyList<string> readerGroups, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken)
        {
            Chunks = chunks;
            return Task.CompletedTask;
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
