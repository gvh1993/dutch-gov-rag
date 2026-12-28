using AwesomeAssertions;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;

namespace DutchGovRag.UnitTests.Answers;

public class SourceCollectorTests
{
    /// <summary>The grounds for refusal of the Woo are in the first part of article 5.1, and search found the second part.</summary>
    [Test]
    public void Collect_GivenPartOfAnArticle_ShouldGiveTheWholeArticle()
    {
        var sources = Collect(Part("Artikel 1", "Tweede lid.", "Eerste lid. Tweede lid."));

        sources.Should().ContainSingle().Which.Text.Should().Be("Eerste lid. Tweede lid.");
    }

    [Test]
    public void Collect_GivenTwoPartsOfAnArticle_ShouldGiveItOnceInThePlaceOfTheBest()
    {
        var sources = Collect(
            Part("Artikel 1", "Tweede lid.", "Eerste lid. Tweede lid."),
            Part("Artikel 2", "Iets anders.", "Iets anders."),
            Part("Artikel 1", "Eerste lid.", "Eerste lid. Tweede lid."));

        sources.Select(source => source.Text).Should().Equal("Eerste lid. Tweede lid.", "Iets anders.");
    }

    /// <summary>For example two sections "Termijnen" in one document, or two documents with the same title.</summary>
    [Test]
    [Arguments("https://example.com/a", "https://example.com/a", "Iets anders.")]
    [Arguments("https://example.com/a#1", "https://example.com/a#2", "Eerste lid.")]
    public void Collect_GivenOtherTextWithTheSameCitation_ShouldKeepThemApart(string firstSource, string secondSource, string secondText)
    {
        var first = new DocumentChunk("Regeling, Termijnen", "Eerste lid.", new Uri(firstSource));
        var second = new DocumentChunk("Regeling, Termijnen", secondText, new Uri(secondSource));

        Collect(first, second).Should().HaveCount(2);
    }

    [Test]
    public void Collect_GivenVeryLongArticle_ShouldNotLoseTheOtherResults()
    {
        var longArticle = new string('x', 15_000);
        var found = new[]
        {
            Part("Artikel 1", "Deel 7.", longArticle), Part("Artikel 2", new string('y', 2000), new string('y', 2000)), Part("Artikel 1", "Deel 3.", longArticle),
        };

        var sources = Collect(found);

        sources.Select(source => source.Text).Should().Equal("Deel 7.", "Deel 3.", found[1].Text);
    }

    /// <summary>Otherwise the start of the prompt, with the instructions, does not reach the model.</summary>
    [Test]
    [Arguments(6000, 3)]
    [Arguments(30_000, 1)]
    public void Collect_GivenVeryLongTexts_ShouldOnlyGiveTheBestThatFit(int length, int expected)
    {
        var found = Enumerable.Range(1, 10).Select(number => Part($"Artikel {number}", new string('x', length), new string('x', length))).ToArray();

        Collect(found).Should().Equal(found.Take(expected));
    }

    private static DocumentChunk Part(string article, string text, string articleText) =>
        new($"Wet, {article}", text, new Uri("https://example.com")) { ArticleText = articleText };

    private static IReadOnlyList<DocumentChunk> Collect(params DocumentChunk[] found) =>
        SourceCollector.Collect([.. found.Select(chunk => new SearchResult(chunk, 0.5))]);
}
