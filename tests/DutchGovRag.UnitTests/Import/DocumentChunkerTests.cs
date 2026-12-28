using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Documents;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.UnitTests.Import;

public class DocumentChunkerTests
{
    private static readonly Uri Source = new("https://wetten.overheid.nl/BWBR0005537");

    [Test]
    public void Split_GivenShortArticle_ShouldGiveOneChunkWithItsContext()
    {
        var chunks = DocumentChunker.Split(LawWith(Article("Artikel 1", "1 First.", "2 Second.")));

        chunks.Should().Equal(new DocumentChunk(
            "Testwet, Artikel 1",
            "Testwet, Artikel 1 (Scope)\nHoofdstuk 1\n\n1 First.\n2 Second.",
            Source));
    }

    [Test]
    public void Split_GivenTwoShortArticles_ShouldNotCombineThem()
    {
        var chunks = DocumentChunker.Split(LawWith(Article("Artikel 1", "First."), Article("Artikel 2", "Second.")));

        chunks.Select(chunk => chunk.Citation).Should().Equal("Testwet, Artikel 1", "Testwet, Artikel 2");
    }

    [Test]
    public void Split_GivenLongArticle_ShouldSplitBetweenBlocksAndRepeatContext()
    {
        var a = new string('a', 1200);
        var b = new string('b', 799);
        var c = new string('c', 10);

        var chunks = DocumentChunker.Split(LawWith(Article("Artikel 1", a, b, c)));

        // a + newline + b is exactly the maximum, so c starts the second chunk.
        chunks.Should().HaveCount(2);
        chunks[0].Text.Should().EndWith($"\n\n{a}\n{b}");
        chunks[1].Text.Should().StartWith("Testwet, Artikel 1").And.EndWith($"\n\n{c}");
    }

    [Test]
    public void Join_GivenThePartsOfAnArticle_ShouldGiveTheTextFromBeforeTheSplit()
    {
        var blocks = new[] { new string('a', 1500), new string('b', 1500), new string('c', 1500) };
        var parts = DocumentChunker.Split(LawWith(Article("Artikel 1", blocks)));

        var whole = DocumentChunker.Join(parts);

        parts.Should().HaveCount(3);
        whole.Should().Be(parts[0] with { Text = $"Testwet, Artikel 1 (Scope)\nHoofdstuk 1\n\n{string.Join('\n', blocks)}" });
    }

    [Test]
    public void Split_GivenBlockLongerThanMaximum_ShouldKeepItWhole()
    {
        var block = new string('a', DocumentChunker.MaxTextLength + 1);

        var chunks = DocumentChunker.Split(LawWith(Article("Artikel 1", block)));

        chunks.Should().ContainSingle().Which.Text.Should().EndWith(block);
    }

    [Test]
    public void Split_GivenInternalDocument_ShouldGiveOneChunkPerSection()
    {
        var source = new Uri("https://intranet.example/handleiding");
        var document = new InternalDocument(new DocumentId("handleiding"), new DocumentName("Handleiding"), source, ["/legal"],
            [new DocumentSection(new DocumentName("1. Doel"), "First.\nSecond."), new DocumentSection(new DocumentName("2. Regels"), "Third.")]);

        DocumentChunker.Split(document).Should().Equal(
            new DocumentChunk("Handleiding, 1. Doel", "Handleiding, 1. Doel\n\nFirst.\nSecond.", source),
            new DocumentChunk("Handleiding, 2. Regels", "Handleiding, 2. Regels\n\nThird.", source));
    }

    private static Law LawWith(params Article[] articles) =>
        new(new BwbId("BWBR0005537"), "Testwet", new DateOnly(2026, 1, 1), articles);

    private static Article Article(string label, params string[] blocks) =>
        new(label, "Scope", ["Hoofdstuk 1"], blocks, Source);
}
