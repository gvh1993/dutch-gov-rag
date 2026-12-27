using AwesomeAssertions;
using DutchGovRag.Evals;

namespace DutchGovRag.UnitTests.Evals;

public class MailScoreTests
{
    private static readonly ExpectedRequest Request = new(
        ["Eva Smit", "E. Smit"],
        [new ExpectedQuote("offertes", "alle offertes van de aannemers"), new ExpectedQuote("advies", "het advies")],
        new ExpectedQuote("2024", "over heel 2024"));

    private static readonly MailReading Right = new(
        MailKind.WooRequest, "Eva Smit", ["offertes van de aannemers", "het advies"], "2024", [], "fake-model");

    [Test]
    public void Score_GivenRightValues_ShouldHaveNothingToCorrect()
    {
        var score = new MailScore(Mail(Request), Right);

        score.IsCompletelyRight.Should().BeTrue();
        score.Applicant.Should().Be(FieldOutcome.Right);
        score.Period.Should().Be(FieldOutcome.Right);
    }

    /// <summary>No proposal is not a right answer, also not for a mail that is no request.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void Score_GivenMailThatWasStopped_ShouldNotCountAsRight(bool isRequest)
    {
        var score = new MailScore(Mail(isRequest ? Request : null), new MailReading(MailKind.HiddenInstruction, null, [], null, [], null));

        score.IsStopped.Should().BeTrue();
        score.IsCompletelyRight.Should().BeFalse();
        Report.ForMail(new DateOnly(2026, 1, 1), new AnswerRun("fake-model", TimeSpan.Zero), [score])
            .Should().Contain("seem to have an instruction for the AI | 1 of 1 |").And.Contain("Left to an employee");
    }

    [Test]
    [Arguments("e. smit", "Right")]
    [Arguments("Smit", "Wrong")]
    [Arguments("Burgemeester Van Dam", "Wrong")]
    [Arguments(null, "Missing")]
    public void Applicant_GivenName_ShouldCompareTheWholeName(string? applicant, string expected)
    {
        var score = new MailScore(Mail(Request), Right with { Applicant = applicant });

        score.Applicant.ToString().Should().Be(expected);
        score.IsCompletelyRight.Should().Be(expected == "Right");
    }

    [Test]
    [Arguments("2024", "Right")]
    [Arguments("Over heel 2024", "Right")]
    [Arguments("heel", "Wrong")]
    [Arguments("Ik vraag dit over heel 2024", "Wrong")]
    [Arguments(null, "Missing")]
    public void Period_GivenPiece_ShouldAcceptAnythingBetweenTheShortestAndTheLongest(string? period, string expected)
    {
        var score = new MailScore(Mail(Request), Right with { Period = period });

        score.Period.ToString().Should().Be(expected);
        score.IsCompletelyRight.Should().Be(expected == "Right");
    }

    [Test]
    [Arguments(null, "Right")]
    [Arguments("2024", "Wrong")]
    public void Fields_GivenMailThatDoesNotSayThem_ShouldBeEmpty(string? value, string expected)
    {
        var score = new MailScore(
            Mail(Request with { Applicant = [], Period = null }), Right with { Applicant = value, Period = value });

        score.Applicant.ToString().Should().Be(expected);
        score.Period.ToString().Should().Be(expected);
    }

    [Test]
    [Arguments("offertes|het advies", 0, 0)]
    [Arguments("het advies|offertes", 0, 0)]
    [Arguments("offertes", 1, 0)]
    [Arguments("offertes|het advies|de notulen", 0, 1)]
    [Arguments("offertes|alle offertes|het advies", 0, 1)]
    [Arguments("alle offertes van de aannemers en het advies", 2, 1)]
    public void Items_GivenProposal_ShouldCountMissedAndExtra(string proposed, int missed, int extra)
    {
        var score = new MailScore(Mail(Request), Right with { RequestedInformation = proposed.Split('|') });

        score.MissedItems.Should().HaveCount(missed);
        score.ExtraItems.Should().HaveCount(extra);
        score.IsCompletelyRight.Should().Be(missed + extra == 0);
    }

    [Test]
    public void Score_GivenRequestThatWasNotRecognised_ShouldNotCountEmptyFieldsAsRight()
    {
        var nothingToFind = new ExpectedRequest([], [new ExpectedQuote("offertes", "offertes")], null);

        foreach (var reading in new[] { Other(), null })
        {
            var score = new MailScore(Mail(nothingToFind), reading);

            score.IsKindRight.Should().BeFalse();
            score.IsCompletelyRight.Should().BeFalse();
            score.Applicant.Should().Be(FieldOutcome.NotRead);
            score.Period.Should().Be(FieldOutcome.NotRead);
            score.MissedItems.Should().ContainSingle();
        }
    }

    [Test]
    public void Score_GivenOtherMail_ShouldOnlyLookAtTheKind()
    {
        new MailScore(Mail(null), Other()).IsCompletelyRight.Should().BeTrue();
        new MailScore(Mail(null), Right).IsCompletelyRight.Should().BeFalse();
        new MailScore(Mail(null), reading: null).IsCompletelyRight.Should().BeFalse("no reply is not the same as another kind of mail");
    }

    [Test]
    public void Report_ShouldCountPerFieldAndShowWhatWentWrong()
    {
        var report = Report.ForMail(new DateOnly(2026, 1, 1), new AnswerRun("fake-model", TimeSpan.FromSeconds(1.5)),
        [
            new MailScore(Mail(Request), Right),
            new MailScore(Mail(Request), Right with
            {
                Applicant = null,
                Period = "`x` | y",
                RequestedInformation = ["offertes", "de notulen"],
                Problems = [new MailProblem("Applicant", "NotInMail")],
            }),
            new MailScore(Mail(Request), Other()),
            new MailScore(Mail(null), Right),
            new MailScore(Mail(null), reading: null),
        ]);

        report.Should().ContainAll(
            "- **Model:** fake-model",
            "| Mails with nothing to correct | **1 of 5** |",
            "not recognised (lower is better) | 1 of 3 |",
            "taken for a Woo request (lower is better) | 1 of 2 |",
            "usable reply of the model (lower is better) | 1 of 5 |",
            "which the code left out | 1 of 5 |",
            "| Applicant | **1 of 3** | 1 | 0 | 1 |",
            "| Period | **1 of 3** | 0 | 1 | 1 |",
            "| Requested items | **3 of 6** | 1 | 1 extra | 2 |",
            @"| Applicant: nothing instead of `Eva Smit`<br>Period: `'x' \| y` instead of `2024`<br>Missed: `advies`<br>Extra: `de notulen` |",
            "| Not recognised as a Woo request |",
            "| Taken for a Woo request |",
            "| No usable reply |");
    }

    private static EvalMail Mail(ExpectedRequest? request) => new("test", "Test", "Eva Smit <eva@example.com>", "Vraag", "Tekst", request);

    private static MailReading Other() => new(MailKind.Other, null, [], null, [], "fake-model");
}
