using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;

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

        writer.Replacements.Should().ContainSingle().Which.Chunks.Select(chunk => (chunk.Chunk.Citation, chunk.Embedding.Span[0]))
            .Should().Equal(Enumerable.Range(1, 40).Select(number => ($"Testwet, Artikel {number}", (float)number)));
    }

    /// <summary>By default no questions are written, so a missing chat client is no problem.</summary>
    private static ImportLawHandler CreateHandler(ILawSource source, IChunkWriter writer, TimeProvider time) =>
        new(new LawIndexer(
            source, new ChunkIndexer(new NumberEmbeddingGenerator(), new QuestionWriter(chatClient: null!), writer, new ImportOptions()), time));

    private sealed class StubLawSource(int articleCount) : ILawSource
    {
        public DateOnly RequestedDate { get; private set; }

        public Task<LawSourceResult> GetInForceAsync(
            BwbId id, DateOnly date, string? knownFingerprint, CancellationToken cancellationToken)
        {
            RequestedDate = date;

            return Task.FromResult<LawSourceResult>(new LawSourceResult.Found(TestLaw.Create(id, date, articleCount), "fingerprint"));
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
