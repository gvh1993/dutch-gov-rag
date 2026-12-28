using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using DutchGovRag.Application.Features.WooRequests;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Domain.WooRequests;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DutchGovRag.WebTests;

/// <summary>Each test has its own requests, because a list with the requests of other tests is never empty.</summary>
[ClassDataSource<WebFactory>(Shared = SharedType.PerTestSession)]
public sealed partial class WooRequestStatusFilterTests(WebFactory factory) : IAsyncDisposable
{
    private const string ListPage = "http://localhost:5090/woo-verzoeken";

    private static readonly Employee Employee = new("id-1", "Test");

    private readonly InMemoryWooRequests _requests = new();
    private WebApplicationFactory<Program> _web = null!;

    [Before(Test)]
    public void UseOwnRequests() => _web = factory.WithWebHostBuilder(builder => builder
        .ConfigureTestServices(services => services.AddSingleton<IWooRequestStore>(_requests)));

    public async ValueTask DisposeAsync() => await _web.DisposeAsync();

    [Test]
    public async Task List_GivenNoStatusInTheAddress_ShouldShowEveryRequestAndAlleAsChoice()
    {
        await AddTwoToReviewAndOneApprovedAsync();

        var page = await OpenAsync(ListPage);

        SubjectsIn(page).Should().BeEquivalentTo("Bomen", "Parkeren", "Subsidie");
        ActiveChoiceIn(page).Should().Be("Alle");
    }

    [Test]
    [Arguments("Te beoordelen", new[] { "Bomen", "Parkeren" })]
    [Arguments("Goedgekeurd", new[] { "Subsidie" })]
    [Arguments("Alle", new[] { "Bomen", "Parkeren", "Subsidie" })]
    public async Task List_GivenChoice_ShouldShowOnlyThoseRequestsAndTheChoice(string choice, string[] expectedSubjects)
    {
        await AddTwoToReviewAndOneApprovedAsync();
        var (browser, _) = await factory.LogInAsync("jurist", _web);
        using var __ = browser;

        var page = await browser.OpenAsync(LinkOf(choice, await browser.OpenAsync(ListPage)));
        var refreshed = await browser.OpenAsync(page.Address.AbsoluteUri);

        SubjectsIn(page).Should().BeEquivalentTo(expectedSubjects);
        ActiveChoiceIn(page).Should().Be(choice);
        SubjectsIn(refreshed).Should().BeEquivalentTo(expectedSubjects, "the address holds the choice");
    }

    [Test]
    public async Task List_GivenStatusWithoutRequests_ShouldSaySo()
    {
        await AddTwoToReviewAndOneApprovedAsync();

        var page = await OpenAsync($"{ListPage}?status=afgewezen");

        SubjectsIn(page).Should().BeEmpty();
        ActiveChoiceIn(page).Should().Be("Afgewezen");
        page.Html.Should().Contain("Er zijn geen verzoeken met de status Afgewezen.").And.NotContain("Er zijn nog geen verzoeken.");
    }

    [Test]
    public async Task List_GivenRejectedRequest_ShouldShowItUnderThatStatus()
    {
        await AddAsync("Bomen");
        (await AddAsync("Klacht")).Reject("Dit is geen verzoek", Employee, DateTimeOffset.UtcNow);

        var page = await OpenAsync($"{ListPage}?status=afgewezen");

        SubjectsIn(page).Should().Equal("Klacht");
    }

    [Test]
    public async Task List_GivenChoiceAndNoRequestsAtAll_ShouldSayThereAreNone()
    {
        var page = await OpenAsync($"{ListPage}?status=afgewezen");

        page.Html.Should().Contain("Er zijn nog geen verzoeken.").And.NotContain("met de status");
    }

    [Test]
    [Arguments("bestaat-niet")]
    [Arguments("1")]
    [Arguments("")]
    public async Task List_GivenUnknownStatus_ShouldShowEveryRequestAndAlleAsChoice(string status)
    {
        await AddTwoToReviewAndOneApprovedAsync();

        var page = await OpenAsync($"{ListPage}?status={status}");

        page.Status.Should().Be(HttpStatusCode.OK);
        SubjectsIn(page).Should().BeEquivalentTo("Bomen", "Parkeren", "Subsidie");
        ActiveChoiceIn(page).Should().Be("Alle");
    }

    private async Task<Page> OpenAsync(string address)
    {
        var (browser, _) = await factory.LogInAsync("jurist", _web);
        using var __ = browser;

        return await browser.OpenAsync(address);
    }

    private async Task AddTwoToReviewAndOneApprovedAsync()
    {
        await AddAsync("Bomen");
        await AddAsync("Parkeren");
        var approved = await AddAsync("Subsidie");
        approved.Approve(new WooRequestDetails("Eva Smit", ["de verslagen"], null, approved.ReceivedOn), Employee, DateTimeOffset.UtcNow);
    }

    private async Task<WooRequest> AddAsync(string subject)
    {
        var mail = new IncomingMail("Eva Smit <eva@example.com>", subject, "Graag ontvang ik de verslagen.");
        var request = WooRequest.WithoutProposal(mail, new DateOnly(2026, 9, 1), Employee, DateTimeOffset.UtcNow);
        await _requests.AddAsync(request, CancellationToken.None);

        return request;
    }

    private static IEnumerable<string> SubjectsIn(Page page) => SubjectCell().Matches(page.Html).Select(match => match.Groups[1].Value);

    private static string ActiveChoiceIn(Page page) => ActiveChoice().Match(page.Html).Groups[1].Value;

    private static string LinkOf(string choice, Page page)
    {
        var link = Regex.Match(page.Html, $"""<a href="([^"]*)"[^>]*>{choice}</a>""");
        link.Success.Should().BeTrue($"the page should have a link to choose '{choice}'");

        return new Uri(page.Address, link.Groups[1].Value).AbsoluteUri;
    }

    [GeneratedRegex("""<tr>\s*<td><a [^>]*>[^<]*</a></td>\s*<td>([^<]*)</td>""")]
    private static partial Regex SubjectCell();

    [GeneratedRegex("""<a [^>]*aria-current="true"[^>]*>([^<]*)</a>""")]
    private static partial Regex ActiveChoice();
}
