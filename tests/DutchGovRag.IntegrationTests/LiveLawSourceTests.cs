using System.Net;
using AwesomeAssertions;
using DutchGovRag.Application.Features.Ingestion;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DutchGovRag.IntegrationTests;

/// <summary>
/// Checks our assumptions about the real government sites: the format of the open data, and that the links we cite
/// lead to the article. Runs in its own workflow, so an outage of those sites does not block a merge.
/// </summary>
[Category("Live")]
public class LiveLawSourceTests
{
    // A fixed date, so the expected text does not change when the law does.
    private static readonly DateOnly Date = new(2026, 12, 22);

    [Test]
    [Arguments("BWBR0005537", "Artikel 3:4", "nadelige gevolgen van een besluit")]
    [Arguments("BWBR0045754", "Artikel 1.1", "recht op toegang tot publieke informatie")]
    [Arguments("BWBR0001840", "Algemene bepaling", "democratische rechtsstaat")]
    public async Task Article_ShouldBeReadAndItsLinkShouldShowTheSameText(string id, string label, string phrase)
    {
        await using var services = new ServiceCollection()
            .AddInfrastructure(new ConfigurationBuilder()
                .AddInMemoryCollection([new("ConnectionStrings:ragdb", "Host=unused")])
                .Build())
            .BuildServiceProvider();

        var law = await services.GetRequiredService<ILawSource>()
            .GetInForceAsync(new BwbId(id), Date, CancellationToken.None);

        var article = law!.Articles.Single(article => article.Label == label);
        string.Join('\n', article.Blocks).Should().Contain(phrase);

        using var browser = new HttpClient();
        using var page = await browser.GetAsync(article.Source);

        page.StatusCode.Should().Be(HttpStatusCode.OK);
        (await page.Content.ReadAsStringAsync()).Should().Contain(phrase, $"{article.Source} should show the article");
    }
}
