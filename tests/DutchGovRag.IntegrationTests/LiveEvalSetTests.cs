using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.Evals;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace DutchGovRag.IntegrationTests;

/// <summary>
/// Checks that the articles in the evals exist in the laws of today. Otherwise a typo, or an article that was repealed,
/// would look like a mistake of the assistant.
/// </summary>
[Category("Live")]
public class LiveEvalSetTests
{
    [Test]
    public async Task Articles_ShouldExistInTheLawsInForce()
    {
        await using var services = LiveServices.Create();
        var lawSource = services.GetRequiredService<ILawSource>();
        var evalSet = EvalSet.Load();

        var citations = new List<string>();
        foreach (var id in evalSet.Laws)
        {
            var result = await lawSource.GetInForceAsync(
                new BwbId(id), DateOnly.FromDateTime(DateTime.UtcNow), knownFingerprint: null, CancellationToken.None);
            var found = result.Should().BeOfType<LawSourceResult.Found>().Subject;
            citations.AddRange(DocumentChunker.Split(found.Law).Select(chunk => chunk.Citation));
        }

        citations.Should().Contain(evalSet.Questions.SelectMany(question => question.Articles));
    }
}
