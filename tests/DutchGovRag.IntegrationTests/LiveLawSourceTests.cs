using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DutchGovRag.IntegrationTests;

/// <summary>
/// Checks our assumptions about the format of the real open data. Runs in its own workflow, so an outage of the
/// repository does not block a merge. The cited links are not opened: they lead to wetten.overheid.nl, which refuses
/// automated visitors.
/// </summary>
[Category("Live")]
public class LiveLawSourceTests
{
    // A fixed date, so the expected values do not change when the law does.
    private static readonly DateOnly Date = new(2026, 12, 22);

    [Test]
    [Arguments("BWBR0005537", "Artikel 3:4", "nadelige gevolgen van een besluit",
        "https://wetten.overheid.nl/jci1.3:c:BWBR0005537&hoofdstuk=3&afdeling=3.2&artikel=3:4&z=2026-12-11&g=2026-12-11")]
    [Arguments("BWBR0045754", "Artikel 1.1", "recht op toegang tot publieke informatie",
        "https://wetten.overheid.nl/jci1.3:c:BWBR0045754&hoofdstuk=1&artikel=1.1&z=2026-08-15&g=2026-08-15")]
    [Arguments("BWBR0001840", "Algemene bepaling", "democratische rechtsstaat",
        "https://wetten.overheid.nl/BWBR0001840/2023-02-22")]
    public async Task GetInForce_ShouldReadArticleWithTextAndLink(string id, string label, string phrase, string source)
    {
        await using var services = new ServiceCollection()
            .AddInfrastructure(new ConfigurationBuilder()
                .AddInMemoryCollection([
                    new("ConnectionStrings:ragdb", "Host=unused"),
                    new("ConnectionStrings:embeddings", "Endpoint=http://unused;Model=unused"),
                    new("ConnectionStrings:chat", "Endpoint=http://unused;Model=unused"),
                ])
                .Build())
            .BuildServiceProvider();

        var law = await services.GetRequiredService<ILawSource>()
            .GetInForceAsync(new BwbId(id), Date, CancellationToken.None);

        var article = law!.Articles.Single(article => article.Label == label);
        string.Join('\n', article.Blocks).Should().Contain(phrase);
        article.Source.Should().Be(new Uri(source));
    }
}
