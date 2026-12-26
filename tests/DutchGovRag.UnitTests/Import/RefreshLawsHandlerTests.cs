using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.UnitTests.Import;

public class RefreshLawsHandlerTests
{
    private static readonly BwbId Id = new("BWBR0000001");
    private static readonly BwbId OtherId = new("BWBR0000002");
    private static readonly DateOnly ValidFrom = new(2026, 7, 1);

    private readonly RecordingWriter _writer = new();

    [Test]
    [Arguments("old")]
    [Arguments(null)]
    public async Task Handle_GivenOtherOrUnknownFingerprint_ShouldReplaceTheText(string? storedFingerprint)
    {
        var results = await RefreshAsync(
            [new ImportedLaw(Id, storedFingerprint)], _ => new LawSourceResult.Found(TestLaw.Create(Id, ValidFrom, articleCount: 2), "new"));

        results.Should().Equal(new RefreshLawResult.Refreshed(Id, "Testwet", ValidFrom, ChunkCount: 2));
        var replacement = _writer.Replacements.Should().ContainSingle().Subject;
        replacement.DocumentId.Should().Be(Id.Value);
        replacement.Fingerprint.Should().Be("new");
        replacement.Chunks.Should().HaveCount(2);
    }

    [Test]
    public async Task Handle_GivenUnchangedLaw_ShouldNotStoreAnything()
    {
        var results = await RefreshAsync([new ImportedLaw(Id, "same")], _ => new LawSourceResult.Unchanged());

        results.Should().Equal(new RefreshLawResult.Unchanged(Id));
        _writer.Replacements.Should().BeEmpty();
    }

    [Test]
    public async Task Handle_GivenLawNoLongerInForce_ShouldRemoveItsText()
    {
        var results = await RefreshAsync([new ImportedLaw(Id, "old")], _ => new LawSourceResult.NotInForce());

        results.Should().Equal(new RefreshLawResult.NotInForce(Id));
        var replacement = _writer.Replacements.Should().ContainSingle().Subject;
        replacement.Chunks.Should().BeEmpty();
        replacement.Fingerprint.Should().BeNull("otherwise the same version would not come back when it is in force again");
    }

    [Test]
    public async Task Handle_GivenNewVersionWithoutArticles_ShouldKeepTheText()
    {
        var results = await RefreshAsync(
            [new ImportedLaw(Id, "old")], _ => new LawSourceResult.Found(TestLaw.Create(Id, ValidFrom, articleCount: 0), "new"));

        results.Should().Equal(new RefreshLawResult.WithoutArticles(Id));
        _writer.Replacements.Should().BeEmpty();
    }

    [Test]
    public async Task Handle_GivenLawThatTheSourceDoesNotKnow_ShouldKeepItsText()
    {
        var results = await RefreshAsync([new ImportedLaw(Id, "old")], _ => new LawSourceResult.Unknown());

        results.Should().Equal(new RefreshLawResult.Unknown(Id));
        _writer.Replacements.Should().BeEmpty();
    }

    [Test]
    public async Task Handle_GivenLawThatFails_ShouldKeepItsTextAndRefreshTheOthers()
    {
        var failure = new HttpRequestException("No connection.");

        var results = await RefreshAsync(
            [new ImportedLaw(Id, "old"), new ImportedLaw(OtherId, "old")],
            id => id == Id ? throw failure : new LawSourceResult.Found(TestLaw.Create(id, ValidFrom), "new"));

        results.Should().Equal(new RefreshLawResult.Failed(Id, failure), new RefreshLawResult.Refreshed(OtherId, "Testwet", ValidFrom, ChunkCount: 1));
        _writer.Replacements.Should().ContainSingle().Which.DocumentId.Should().Be(OtherId.Value);
    }

    [Test]
    public async Task Handle_GivenApplicationThatStops_ShouldNotReportAFailure()
    {
        using var stopping = new CancellationTokenSource();

        var refresh = () => RefreshAsync([new ImportedLaw(Id, "old")], _ =>
        {
            stopping.Cancel();
            throw new OperationCanceledException(stopping.Token);
        }, stopping.Token);

        await refresh.Should().ThrowAsync<OperationCanceledException>();
    }

    private async Task<List<RefreshLawResult>> RefreshAsync(
        IReadOnlyList<ImportedLaw> imported, Func<BwbId, LawSourceResult> source, CancellationToken cancellationToken = default)
    {
        var indexer = new LawIndexer(new StubLawSource(source), new ChunkIndexer(new NumberEmbeddingGenerator(), new QuestionWriter(chatClient: null!), _writer, new ImportOptions()), TimeProvider.System);
        var results = new List<RefreshLawResult>();
        await foreach (var result in new RefreshLawsHandler(new StubImportedLaws(imported), indexer).HandleAsync(cancellationToken))
        {
            results.Add(result);
        }

        return results;
    }

    private sealed class StubImportedLaws(IReadOnlyList<ImportedLaw> laws) : IImportedLaws
    {
        public Task<IReadOnlyList<ImportedLaw>> GetAllAsync(CancellationToken cancellationToken) => Task.FromResult(laws);
    }

    private sealed class StubLawSource(Func<BwbId, LawSourceResult> find) : ILawSource
    {
        public Task<LawSourceResult> GetInForceAsync(
            BwbId id, DateOnly date, string? knownFingerprint, CancellationToken cancellationToken) => Task.FromResult(find(id));
    }
}
