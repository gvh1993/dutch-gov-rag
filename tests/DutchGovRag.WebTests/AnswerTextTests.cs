using AwesomeAssertions;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Web.Components;

namespace DutchGovRag.WebTests;

public class AnswerTextTests
{
    private static readonly AnswerSource[] Sources =
    [
        new(1, "Testwet, Artikel 1", new Uri("https://wetten.overheid.nl/1")),
        new(3, "Testwet, Artikel 3", new Uri("https://wetten.overheid.nl/3")),
    ];

    [Test]
    [Arguments("Geen verwijzing.", "")]
    [Arguments("Vier weken [1].", "1")]
    [Arguments("[1, 3] Vier weken [3]", "1 3 3")]
    [Arguments("Onbekend [2] en in 1 week", "")]
    public void Split_GivenAnswer_ShouldLinkKnownReferencesAndKeepTheText(string answer, string links)
    {
        var parts = AnswerText.Split(answer, Sources).ToList();

        string.Concat(parts.Select(part => part.Text)).Should().Be(answer);
        string.Join(' ', parts.Where(part => part.Source is not null).Select(part => part.Source!.Number)).Should().Be(links);
    }
}
