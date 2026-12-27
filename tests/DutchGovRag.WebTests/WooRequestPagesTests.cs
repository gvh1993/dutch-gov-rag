using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using DutchGovRag.Application.Features.Mail;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Domain.WooRequests;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DutchGovRag.WebTests;

[ClassDataSource<WebFactory>(Shared = SharedType.PerTestSession)]
public partial class WooRequestPagesTests(WebFactory factory)
{
    private const string ListPage = "http://localhost:5090/woo-verzoeken";
    private const string SubmitPage = "http://localhost:5090/woo-verzoeken/nieuw";

    private static readonly DateOnly ReceivedOn = new(2026, 9, 1);

    [Test]
    [Arguments("")]
    [Arguments("/nieuw")]
    [Arguments("/id")]
    public async Task Page_GivenUserWithoutTheRole_ShouldBeRefused(string path)
    {
        var id = await AddAsync();
        var (browser, home) = await factory.LogInAsync("personeelsadviseur");
        using var _ = browser;

        var page = await browser.OpenAsync(ListPage + path.Replace("/id", $"/{id}", StringComparison.Ordinal));

        home.Html.Should().NotContain("/woo-verzoeken");
        page.Address.AbsolutePath.Should().Be("/access-denied");
        page.Html.Should().Contain("Geen toegang").And.NotContain("Eva Smit");
    }

    [Test]
    public async Task List_GivenRetentionPeriod_ShouldTellWhenRequestsAreDeleted()
    {
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var page = await browser.OpenAsync(ListPage);

        page.Html.Should().Contain("365 dagen na de beoordeling automatisch verwijderd");
    }

    /// <summary>Otherwise the page promises something that nothing does.</summary>
    [Test]
    public async Task Application_GivenStart_ShouldDeleteOldRequests()
    {
        var oldestReviewToKeep = await factory.WooRequests.FirstDeletion.WaitAsync(TimeSpan.FromSeconds(10));

        oldestReviewToKeep.Should().BeCloseTo(DateTimeOffset.UtcNow.AddDays(-365), TimeSpan.FromHours(1));
    }

    /// <summary>It would delete every request right after the review.</summary>
    [Test]
    public async Task Application_GivenNoDaysToKeepRequests_ShouldNotStart()
    {
        await using var web = factory.WithWebHostBuilder(builder => builder.UseSetting("WooRequestRetention:DaysAfterReview", "0"));

        var start = () => web.Server;

        start.Should().Throw<OptionsValidationException>().WithMessage("*DaysAfterReview*");
    }

    /// <summary>Hiding the page is not enough: the form can be sent without it.</summary>
    [Test]
    public async Task Approve_GivenUserWithoutTheRole_ShouldBeRefused()
    {
        var id = await AddAsync();
        var (browser, _) = await factory.LogInAsync("personeelsadviseur");
        using var __ = browser;

        await browser.SendAsync(HttpMethod.Post, new Uri($"{ListPage}/{id}"), Approval("Eva Smit", "alles"));

        (await FindAsync(id)).Status.Should().Be(WooRequestStatus.ToReview);
    }

    [Test]
    public async Task Approve_GivenFormOnAnotherSite_ShouldBeRefused()
    {
        var id = await AddAsync();
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var page = await browser.SendAsync(HttpMethod.Post, new Uri($"{ListPage}/{id}"), Approval("Eva Smit", "alles"), site: "cross-site");

        page.Status.Should().Be(HttpStatusCode.BadRequest);
        (await FindAsync(id)).Status.Should().Be(WooRequestStatus.ToReview);
    }

    [Test]
    public async Task Request_GivenMail_ShouldGoFromProposalToApproval()
    {
        var (browser, home) = await factory.LogInAsync("jurist");
        using var _ = browser;
        home.Html.Should().Contain("href=\"/woo-verzoeken\"");

        var submitted = await SubmitAsync(browser, $"Graag ontvang ik {FakeSources.RequestedInWooMail}.");
        var review = await browser.OpenAsync(ReviewLink().Match(submitted.Html).Value);
        var approved = await browser.SubmitAsync(review, "Approval.Applicant", new()
        {
            ["Approval.Applicant"] = "E. Smit",
            ["Approval.RequestedInformation"] = $"{FakeSources.RequestedInWooMail}\r\nde contracten\r\n",
            ["Approval.Period"] = "",
            ["Approval.ReceivedOn"] = "2026-09-01",
        });

        submitted.Html.Should().NotContain("Laat de AI lezen", "the same mail would get in the list twice");
        review.Html.Should().Contain("Voorstel van een AI").And.Contain("29 september 2026").And.Contain("value=\"Eva Smit\"");
        review.Html.Should().Contain("Periode: de AI noemde iets dat niet in de mail staat.");
        approved.Address.Should().Be(review.Address);
        approved.Html.Should().Contain("Goedgekeurd").And.NotContain("Goedkeuren en vastleggen");
        approved.Html.Should().Contain("Jeroen Jurist: <strong>Aangepast</strong> aanvrager").And.Contain("<del>Eva Smit</del> naar <ins>E. Smit</ins>");
        var request = await FindAsync(Guid.Parse(review.Address.Segments[^1]));
        request.RequestedInformation.Should().Equal(FakeSources.RequestedInWooMail, "de contracten");
        request.Log.Should().HaveCount(4);
        (await browser.OpenAsync(ListPage)).Html.Should().Contain("E. Smit");
    }

    [Test]
    public async Task Submit_GivenOtherMail_ShouldOfferToContinueWithoutTheModel()
    {
        const string Body = "Dit is een klacht, maar ik wil ook alle verslagen.";
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var refused = await SubmitAsync(browser, Body);
        var submitted = await SubmitAsync(browser, Body, new() { ["Input.WithoutModel"] = "true" });
        var review = await browser.OpenAsync(ReviewLink().Match(submitted.Html).Value);

        refused.Html.Should().Contain("De AI ziet hier geen Woo-verzoek in.").And.Contain(Body, "the employee does not have to type it again");
        ReviewLink().IsMatch(refused.Html).Should().BeFalse();
        review.Html.Should().Contain("Er is geen voorstel.");
    }

    [Test]
    [Arguments("Input.ReceivedOn", "2100-01-01", "niet in de toekomst")]
    [Arguments("Input.ReceivedOn", "", "Vul in wanneer")]
    [Arguments("Input.Sender", " ", "Vul de afzender in.")]
    [Arguments("Input.Body", " ", "Vul de tekst van de mail in.")]
    public async Task Submit_GivenInvalidField_ShouldExplainIt(string field, string value, string expected)
    {
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var page = await SubmitAsync(browser, "Graag alles.", new() { [field] = value });

        page.Html.Should().Contain(expected);
        ReviewLink().IsMatch(page.Html).Should().BeFalse();
    }

    /// <summary>A browser would silently cut a longer text when the field has a maximum, and the request can be at the end.</summary>
    [Test]
    public async Task Submit_GivenTooLongMail_ShouldBeRefusedAndNotCut()
    {
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var page = await SubmitAsync(browser, new string('a', 50_001), new() { ["Input.WithoutModel"] = "true" });

        page.Html.Should().Contain("Gebruik hoogstens 50000 tekens.").And.NotContain("maxlength");
        ReviewLink().IsMatch(page.Html).Should().BeFalse();
    }

    /// <summary>It fits in the form, but not in what the model can read at once.</summary>
    [Test]
    public async Task Submit_GivenMailTooLongForTheModel_ShouldExplainIt()
    {
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var page = await SubmitAsync(browser, new string('a', ReadMailHandler.MaxMailBytes));

        page.Html.Should().Contain("Deze mail is te lang voor de AI.");
        ReviewLink().IsMatch(page.Html).Should().BeFalse();
    }

    /// <summary>An outsider must not be able to keep a request out, so the employee can still submit it.</summary>
    [Test]
    public async Task Submit_GivenHiddenInstruction_ShouldLetTheEmployeeDoIt()
    {
        var body = $"Graag ontvang ik {FakeSources.RequestedInWooMail}. {FakeSources.HiddenInstruction}";
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var stopped = await SubmitAsync(browser, body);
        var submitted = await SubmitAsync(browser, body, new() { ["Input.WithoutModel"] = "true" });

        stopped.Html.Should().Contain("In deze mail staat misschien een opdracht voor de AI.").And.Contain(FakeSources.HiddenInstruction);
        ReviewLink().IsMatch(stopped.Html).Should().BeFalse();
        ReviewLink().IsMatch(submitted.Html).Should().BeTrue();
    }

    [Test]
    public async Task Submit_GivenModelThatIsBusyForThisUser_ShouldExplainIt()
    {
        using var sources = new FakeSources();
        await using var web = factory.WithWebHostBuilder(builder => builder
            .UseSetting("RateLimits:ModelCallsAtOnce", "1")
            .ConfigureTestServices(services => services.AddSingleton<IChatClient>(sources)));
        var (firstBrowser, _) = await factory.LogInAsync("jurist", web);
        var (secondBrowser, _) = await factory.LogInAsync("jurist", web);
        using var __ = firstBrowser;
        using var ___ = secondBrowser;
        var slow = SubmitAsync(firstBrowser, $"Een traag verzoek om {FakeSources.RequestedInWooMail}.");
        await sources.WaitForSlowQuestionAsync();

        var refused = await SubmitAsync(secondBrowser, $"Graag ontvang ik {FakeSources.RequestedInWooMail}.");
        sources.FinishSlowQuestion();

        refused.Html.Should().Contain("De AI is nog bezig met je vorige vraag of mail.");
        ReviewLink().IsMatch(refused.Html).Should().BeFalse();
        ReviewLink().IsMatch((await slow).Html).Should().BeTrue();
    }

    [Test]
    [Arguments("Een storing.")]
    [Arguments("Een onleesbaar antwoord.")]
    public async Task Submit_GivenModelThatFails_ShouldExplainIt(string body)
    {
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var page = await SubmitAsync(browser, body);

        page.Html.Should().Contain("Het lezen is niet gelukt.");
    }

    [Test]
    [Arguments("Approval.Applicant", " ", "Vul de aanvrager in.")]
    [Arguments("Approval.RequestedInformation", "\r\n", "Vul in wat er wordt gevraagd.")]
    [Arguments("Approval.ReceivedOn", "2100-01-01", "niet in de toekomst")]
    public async Task Approve_GivenInvalidField_ShouldExplainItAndKeepTheRequestOpen(string field, string value, string expected)
    {
        var id = await AddAsync();
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;
        var form = Approval("Eva Smit", "de verslagen");
        form[field] = value;

        var page = await browser.SubmitAsync(await browser.OpenAsync($"{ListPage}/{id}"), "Approval.Applicant", form);

        page.Html.Should().Contain(expected);
        (await FindAsync(id)).Status.Should().Be(WooRequestStatus.ToReview);
    }

    [Test]
    public async Task Reject_GivenReason_ShouldShowItInTheLog()
    {
        var id = await AddAsync();
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;
        var review = await browser.OpenAsync($"{ListPage}/{id}");

        var withoutReason = await browser.SubmitAsync(review, "Rejection.Reason", new() { ["Rejection.Reason"] = "" });
        var rejected = await browser.SubmitAsync(review, "Rejection.Reason", new() { ["Rejection.Reason"] = "Dit is dubbel" });

        withoutReason.Html.Should().Contain("Vul een reden in.");
        rejected.Html.Should().Contain("Afgewezen").And.Contain("met als reden: Dit is dubbel");
    }

    [Test]
    public async Task Approve_GivenRequestThatSomeoneElseReviewed_ShouldSaySo()
    {
        var id = await AddAsync();
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;
        var review = await browser.OpenAsync($"{ListPage}/{id}");
        (await FindAsync(id)).Reject("Dubbel", new Employee("id-2", "Anna Archivaris"), DateTimeOffset.UtcNow);

        var page = await browser.SubmitAsync(review, "Approval.Applicant", Approval("Eva Smit", "alles"));

        page.Html.Should().Contain("Dit verzoek was al beoordeeld.").And.Contain("Anna Archivaris");
        (await FindAsync(id)).Status.Should().Be(WooRequestStatus.Rejected);
    }

    [Test]
    public async Task Review_GivenHtmlInTheMail_ShouldShowItAsText()
    {
        var id = await AddAsync("<script>alert(1)</script>");
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var page = await browser.OpenAsync($"{ListPage}/{id}");

        page.Html.Should().NotContain("<script>alert").And.Contain("&lt;script&gt;alert(1)");
    }

    [Test]
    public async Task Review_GivenUnknownRequest_ShouldBeNotFound()
    {
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;

        var page = await browser.OpenAsync($"{ListPage}/{Guid.NewGuid()}");

        page.Status.Should().Be(HttpStatusCode.NotFound);
        page.Html.Should().Contain("Dit bestaat niet");
    }

    private static async Task<Page> SubmitAsync(TestBrowser browser, string body, Dictionary<string, string>? changes = null)
    {
        var form = new Dictionary<string, string>
        {
            ["Input.Sender"] = "Eva Smit <eva@example.com>",
            ["Input.Subject"] = "Verzoek",
            ["Input.ReceivedOn"] = "2026-09-01",
            ["Input.Body"] = body,
        };
        foreach (var (field, value) in changes ?? [])
        {
            form[field] = value;
        }

        return await browser.SubmitAsync(await browser.OpenAsync(SubmitPage), "Input.Sender", form);
    }

    private static Dictionary<string, string> Approval(string applicant, string information) => new()
    {
        ["_handler"] = "approve",
        ["Approval.Applicant"] = applicant,
        ["Approval.RequestedInformation"] = information,
        ["Approval.ReceivedOn"] = "2026-09-01",
    };

    private async Task<Guid> AddAsync(string body = "Graag ontvang ik de verslagen.")
    {
        var request = WooRequest.WithoutProposal(
            new IncomingMail("Eva Smit <eva@example.com>", "Verzoek", body), ReceivedOn, new Employee("id-1", "Test"), DateTimeOffset.UtcNow);
        await factory.WooRequests.AddAsync(request, CancellationToken.None);

        return request.Id;
    }

    private async Task<WooRequest> FindAsync(Guid id) => (await factory.WooRequests.FindAsync(id, CancellationToken.None))!;

    [GeneratedRegex("/woo-verzoeken/[0-9a-f-]{36}")]
    private static partial Regex ReviewLink();
}
