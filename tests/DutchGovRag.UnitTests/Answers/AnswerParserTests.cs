using AwesomeAssertions;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;

namespace DutchGovRag.UnitTests.Answers;

public class AnswerParserTests
{
    private static readonly DocumentChunk[] Sources =
    [
        new("Testwet, Artikel 1", "Text 1", new Uri("https://wetten.overheid.nl/1")),
        new("Testwet, Artikel 2", "Text 2", new Uri("https://wetten.overheid.nl/2")),
        new("Testwet, Artikel 3", "Text 3", new Uri("https://wetten.overheid.nl/3")),
    ];

    [Test]
    [Arguments("Dat is zes weken [2].", new[] { 2 })]
    [Arguments("Eerst dit [3]. Dan dat [1] en weer dit [3].", new[] { 1, 3 })]
    [Arguments("Dat volgt uit twee artikelen [1, 2].", new[] { 1, 2 })]
    [Arguments("Is het adres onbekend, dan komt het besluit in een krant [1].", new[] { 1 })]
    public void Parse_GivenCitations_ShouldOnlyReturnCitedSources(string reply, int[] expected)
    {
        var answer = AnswerParser.Parse(reply, Sources);

        answer!.Text.Should().Be(reply);
        answer.Sources.Should().Equal(expected.Select(number =>
            new AnswerSource(number, $"Testwet, Artikel {number}", new Uri($"https://wetten.overheid.nl/{number}"))));
    }

    [Test]
    [Arguments("ONBEKEND")]
    [Arguments("Onbekend.")]
    [Arguments("ONBEKEND. De bronnen gaan over iets anders [1].")]
    [Arguments("Dat is zes weken.")]
    [Arguments("Dat is zes weken [4].")]
    [Arguments("Dat is zes weken [1], of acht [0].")]
    [Arguments("Dat is zes weken [99999999999].")]
    [Arguments("")]
    public void Parse_GivenUnknownOrBadCitations_ShouldBeNull(string reply) =>
        AnswerParser.Parse(reply, Sources).Should().BeNull();
}
