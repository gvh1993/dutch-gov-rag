using AwesomeAssertions;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;

namespace DutchGovRag.UnitTests.Answers;

public class SourceCollectorTests
{
    private static readonly DocumentChunk First = Part("Artikel 1", "Eerste lid.");
    private static readonly DocumentChunk Second = Part("Artikel 1", "Tweede lid.");
    private static readonly DocumentChunk Other = Part("Artikel 2", "Iets anders.");

    /// <summary>The grounds for refusal of the Woo are in the first part of article 5.1, and search found the second part.</summary>
    [Test]
    public async Task Collect_GivenPartOfAnArticle_ShouldGiveTheWholeArticleWithOneHeading()
    {
        var sources = await CollectAsync(stored: [First, Second, Other], found: [Second]);

        sources.Should().ContainSingle().Which.Should().Be(First with { Text = "Wet, Artikel 1\n\nEerste lid.\nTweede lid." });
    }

    [Test]
    public async Task Collect_GivenTwoPartsOfAnArticle_ShouldGiveItOnceInThePlaceOfTheBest()
    {
        var sources = await CollectAsync(stored: [First, Second, Other], found: [Second, Other, First]);

        sources.Select(source => source.Citation).Should().Equal("Wet, Artikel 1", "Wet, Artikel 2");
    }

    [Test]
    public async Task Collect_GivenAnotherDocumentWithTheSameCitation_ShouldNotMixThem()
    {
        var otherDocument = First with { Text = "Wet, Artikel 1\n\nVan een ander document.", Source = new Uri("https://example.com/other") };

        var sources = await CollectAsync(stored: [First, otherDocument], found: [First, otherDocument]);

        sources.Should().Equal(First, otherDocument);
    }

    [Test]
    public async Task Collect_GivenArticleThatIsTooLong_ShouldOnlyGiveThePartsThatWereFound()
    {
        var parts = Enumerable.Range(1, 12).Select(number => Part("Artikel 1", $"Lid {number}.".PadRight(2000, 'x'))).ToArray();

        var sources = await CollectAsync(stored: parts, found: [parts[7], Other, parts[2]]);

        sources.Should().Equal(parts[7], Other, parts[2]);
    }

    /// <summary>Otherwise the start of the prompt, with the instructions, does not reach the model.</summary>
    [Test]
    [Arguments(6000, 3)]
    [Arguments(30_000, 1)]
    public async Task Collect_GivenVeryLongArticles_ShouldOnlyGiveTheBestThatFit(int length, int expected)
    {
        var articles = Enumerable.Range(1, 10).Select(number => Part($"Artikel {number}", new string('x', length))).ToArray();

        var sources = await CollectAsync(stored: articles, found: articles);

        sources.Should().Equal(articles.Take(expected));
    }

    [Test]
    public async Task Collect_GivenArticleThatWasRemovedSinceTheSearch_ShouldGiveWhatWasFound()
    {
        var sources = await CollectAsync(stored: [], found: [First]);

        sources.Should().Equal(First);
    }

    private static DocumentChunk Part(string article, string text) =>
        new($"Wet, {article}", $"Wet, {article}\n\n{text}", new Uri($"https://example.com/{Uri.EscapeDataString(article)}"));

    private static Task<IReadOnlyList<DocumentChunk>> CollectAsync(DocumentChunk[] stored, DocumentChunk[] found) =>
        new SourceCollector(new StoredChunks(stored)).CollectAsync(
            [.. found.Select(chunk => new SearchResult(chunk, 0.5))], new Reader("id", []), CancellationToken.None);

    private sealed class StoredChunks(DocumentChunk[] chunks) : IChunkSearch
    {
        public Task<IReadOnlyList<SearchResult>> FindNearestAsync(
            ReadOnlyMemory<float> embedding, Reader reader, int limit, CancellationToken cancellationToken) =>
            throw new NotSupportedException("The search is already done.");

        public Task<IReadOnlyList<DocumentChunk>> FindByCitationAsync(string citation, Reader reader, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DocumentChunk>>([.. chunks.Where(chunk => chunk.Citation == citation)]);
    }
}
