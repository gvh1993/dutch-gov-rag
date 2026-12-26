using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.IntegrationTests.Infrastructure;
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
    // A fixed date, so the expected values do not change when the law does. It lies in a version that already has an end
    // date: a new version can be published days after it took effect, and then also applies to those days.
    private static readonly DateOnly Date = new(2026, 12, 14);

    [Test]
    [Arguments("BWBR0005537", "Artikel 3:4", "nadelige gevolgen van een besluit",
        "https://wetten.overheid.nl/jci1.3:c:BWBR0005537&hoofdstuk=3&afdeling=3.2&artikel=3:4&z=2026-12-11&g=2026-12-11")]
    [Arguments("BWBR0045754", "Artikel 1.1", "recht op toegang tot publieke informatie",
        "https://wetten.overheid.nl/jci1.3:c:BWBR0045754&hoofdstuk=1&artikel=1.1&z=2026-08-15&g=2026-08-15")]
    [Arguments("BWBR0001840", "Algemene bepaling", "democratische rechtsstaat",
        "https://wetten.overheid.nl/BWBR0001840/2023-02-22")]
    public async Task GetInForce_ShouldReadArticleWithTextAndLink(string id, string label, string phrase, string source)
    {
        await using var services = LiveServices.Create();

        var result = await services.GetRequiredService<ILawSource>()
            .GetInForceAsync(new BwbId(id), Date, knownFingerprint: null, CancellationToken.None);

        var law = result.Should().BeOfType<LawSourceResult.Found>().Subject.Law;
        var article = law.Articles.Single(article => article.Label == label);
        string.Join('\n', article.Blocks).Should().Contain(phrase);
        article.Source.Should().Be(new Uri(source));
    }

    [Test]
    public async Task GetInForce_GivenFingerprintOfTheSameVersion_ShouldBeUnchanged()
    {
        await using var services = LiveServices.Create();
        var source = services.GetRequiredService<ILawSource>();
        var woo = new BwbId("BWBR0045754");
        var found = (LawSourceResult.Found)await source.GetInForceAsync(woo, Date, knownFingerprint: null, CancellationToken.None);

        var sameDay = await source.GetInForceAsync(woo, Date, found.Fingerprint, CancellationToken.None);
        var earlierVersion = await source.GetInForceAsync(woo, new DateOnly(2026, 8, 14), found.Fingerprint, CancellationToken.None);

        sameDay.Should().BeOfType<LawSourceResult.Unchanged>();
        earlierVersion.Should().BeOfType<LawSourceResult.Found>();
    }

    [Test]
    public async Task GetInForce_GivenRepealedLaw_ShouldBeNotInForce()
    {
        await using var services = LiveServices.Create();

        // The Wob, which the Woo replaced on 1 May 2022.
        var result = await services.GetRequiredService<ILawSource>()
            .GetInForceAsync(new BwbId("BWBR0005252"), Date, knownFingerprint: null, CancellationToken.None);

        result.Should().BeOfType<LawSourceResult.NotInForce>();
    }
}
