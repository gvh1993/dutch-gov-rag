using AwesomeAssertions;
using DutchGovRag.Evals;

namespace DutchGovRag.UnitTests.Evals;

public class AnswerRunTests
{
    [Test]
    [Arguments(new[] { 90, 2, 4 }, 4)]
    [Arguments(new[] { 90, 2, 4, 6 }, 5)]
    public void Median_GivenOneSlowAnswer_ShouldIgnoreIt(int[] seconds, int expected) =>
        AnswerRun.Median([.. seconds.Select(second => TimeSpan.FromSeconds(second))]).Should().Be(TimeSpan.FromSeconds(expected));
}
