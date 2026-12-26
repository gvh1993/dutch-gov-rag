using System.Net;
using AwesomeAssertions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DutchGovRag.WebTests;

[ClassDataSource<WebFactory>(Shared = SharedType.PerTestSession)]
public class ChatTests(WebFactory factory)
{
    [Test]
    public async Task Page_GivenNoLogin_ShouldAskKeycloakToLogIn()
    {
        using var browser = factory.OpenBrowser();

        var page = await browser.OpenAsync("/");

        page.Address.AbsolutePath.Should().StartWith("/realms/dutch-gov-rag/");
        page.Html.Should().Contain("password");
    }

    [Test]
    [Arguments("/health/live")]
    [Arguments("/app.css")]
    public async Task PublicFile_GivenNoLogin_ShouldBeAvailable(string path)
    {
        using var browser = factory.OpenBrowser();

        var page = await browser.OpenAsync(path);

        page.Status.Should().Be(HttpStatusCode.OK);
        page.Address.AbsolutePath.Should().Be(path);
    }

    /// <summary>These tests have no database, so the application responds but is not ready.</summary>
    [Test]
    public async Task Readiness_GivenDatabaseUnreachable_ShouldBeUnavailable()
    {
        using var browser = factory.OpenBrowser();

        var page = await browser.OpenAsync("/health/ready");

        page.Status.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Test]
    public async Task Page_GivenLogin_ShouldSayThatItIsAnAi()
    {
        var (browser, page) = await factory.LogInAsync("jurist");
        using var _ = browser;

        page.Address.Should().Be(new Uri("http://localhost:5090/"));
        page.Html.Should().Contain("Jeroen Jurist").And.Contain("Je praat met een AI.");
        page.Html.Should().Contain("<body data-enhance-nav=\"false\">", "a script cannot follow a link to the login server");
        page.ContentSecurityPolicy.Should().Contain("default-src 'self'").And.NotContain("unsafe");
    }

    /// <summary>In containers, the application cannot reach the login server at the address that the browser uses.</summary>
    [Test]
    public async Task Login_GivenAuthorityThatTheApplicationCannotReach_ShouldUseTheMetadataAddress()
    {
        await using var web = factory.WithWebHostBuilder(builder => builder
            .UseSetting("Login:Authority", "http://127.0.0.1:1/realms/dutch-gov-rag")
            .UseSetting("Login:MetadataAddress", $"{factory.LoginServer}/.well-known/openid-configuration"));

        var (browser, page) = await factory.LogInAsync("jurist", web);
        using var _ = browser;

        page.Html.Should().Contain("Jeroen Jurist");
    }

    [Test]
    [Arguments("jurist", "/legal")]
    [Arguments("personeelsadviseur", "/human-resources")]
    public async Task Question_GivenUser_ShouldSearchWithTheirOwnGroups(string user, string group)
    {
        var page = await AskAsync(user, FakeSources.Question);

        page.Html.Should().Contain($"Document voor {group}</a>");
    }

    /// <summary>The groups come from the login, so an old login must not keep giving access, also not to an active user.</summary>
    [Test]
    public async Task Login_GivenMoreThanAnHour_ShouldAskKeycloakAgain()
    {
        var clock = new MovableClock();
        await using var web = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options => options.TimeProvider = clock)));
        var (browser, page) = await factory.LogInAsync("jurist", web);
        using var _ = browser;

        clock.Advance(TimeSpan.FromMinutes(50));
        var active = await browser.SubmitAsync(page, "Input.Question", new() { ["Input.Question"] = FakeSources.Question });
        clock.Advance(TimeSpan.FromMinutes(20));
        var late = await browser.SubmitAsync(page, "Input.Question", new() { ["Input.Question"] = "Een vraag na een uur" });
        var again = await browser.OpenAsync("/login");

        active.Html.Should().Contain("Binnen vier weken");
        late.Address.AbsolutePath.Should().Be("/session-expired");
        factory.Sources.Questions.Should().NotContain("Een vraag na een uur");
        again.Html.Should().Contain("Jeroen Jurist", "the session at Keycloak still exists, so no password is needed");
    }

    [Test]
    public async Task Question_GivenAnswerInProgress_ShouldBeRefusedForThatUserOnly()
    {
        await using var web = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimits:ModelCallsAtOnce", "1"));
        var slow = AskAsync("jurist", "Een traag antwoord", web);
        await factory.Sources.WaitForSlowQuestionAsync();

        // Another browser, but the same user.
        var refused = await AskAsync("jurist", FakeSources.Question, web);
        var other = await AskAsync("personeelsadviseur", FakeSources.Question, web);
        factory.Sources.FinishSlowQuestion();

        refused.Html.Should().Contain("Je vorige vraag wordt nog beantwoord");
        other.Html.Should().Contain("Binnen vier weken");
        (await slow).Html.Should().Contain("Binnen vier weken");
    }

    [Test]
    public async Task Question_GivenNoLoginAnymore_ShouldExplainIt()
    {
        var (browser, page) = await factory.LogInAsync("jurist");
        using var _ = browser;
        using var withoutCookies = factory.OpenBrowser();

        var after = await withoutCookies.SubmitAsync(page, "Input.Question", []);

        after.Status.Should().Be(HttpStatusCode.OK);
        after.Address.AbsolutePath.Should().Be("/session-expired");
        after.Html.Should().Contain("Je sessie is verlopen").And.Contain("href=\"/login\"");
    }

    [Test]
    public async Task Answer_GivenReference_ShouldLinkToItsSource()
    {
        var page = await AskAsync("jurist", FakeSources.Question);

        page.Html.Should().Contain("Binnen vier weken [<a href=\"https://intranet.example/document?name=R%26D\"");
        page.Html.Should().Contain("fake-model");
    }

    [Test]
    public async Task Answer_GivenHtml_ShouldShowItAsText()
    {
        var page = await AskAsync("jurist", FakeSources.Question);

        page.Html.Should().NotContain("<script>alert").And.Contain("&lt;script&gt;alert(1)");
    }

    [Test]
    [Arguments("Iets onbekends", "Dat weet ik niet.")]
    [Arguments("Een storing", "De assistent werkt nu niet.")]
    public async Task Question_GivenNoAnswer_ShouldExplainWhy(string question, string expected)
    {
        var page = await AskAsync("jurist", question);

        page.Status.Should().Be(HttpStatusCode.OK);
        page.Html.Should().Contain(expected).And.NotContain("Bronnen</h3>");
    }

    [Test]
    [Arguments(0, "Vul een vraag in.")]
    [Arguments(1001, "Gebruik hoogstens 1000 tekens.")]
    public async Task Question_GivenInvalidLength_ShouldNotBeAnswered(int length, string expected)
    {
        var question = new string('q', length);

        var page = await AskAsync("jurist", question);

        page.Html.Should().Contain(expected);
        factory.Sources.Questions.Should().NotContain(question);
    }

    [Test]
    public async Task Question_GivenFormOnAnotherSite_ShouldBeRefused()
    {
        var (browser, _) = await factory.LogInAsync("jurist");
        using var __ = browser;
        const string Question = "Gesteld door een andere site";

        var page = await browser.SendAsync(
            HttpMethod.Post, new Uri("http://localhost:5090/"), new() { ["_handler"] = "question", ["Input.Question"] = Question }, site: "cross-site");

        page.Status.Should().Be(HttpStatusCode.BadRequest);
        factory.Sources.Questions.Should().NotContain(Question);
    }

    [Test]
    public async Task Logout_GivenLogin_ShouldAlsoEndTheSessionAtKeycloak()
    {
        var (browser, page) = await factory.LogInAsync("jurist");
        using var _ = browser;

        var after = await browser.SubmitAsync(page, "Uitloggen", []);

        after.Address.AbsolutePath.Should().StartWith("/realms/dutch-gov-rag/");
        after.Html.Should().Contain("password", "the next user has to log in");
    }

    /// <summary>The page has expired, but the session at Keycloak has not: the next user must not get into it.</summary>
    [Test]
    public async Task Logout_GivenNoLoginAnymore_ShouldStillEndTheSessionAtKeycloak()
    {
        var (browser, page) = await factory.LogInAsync("jurist");
        using var _ = browser;
        browser.ForgetCookie("assistant");

        var confirm = await browser.SubmitAsync(page, "Uitloggen", []);
        await browser.SubmitAsync(confirm, "confirmLogout", new() { ["confirmLogout"] = "Logout" });
        var next = await browser.OpenAsync("http://localhost:5090/");

        next.Address.AbsolutePath.Should().StartWith("/realms/dutch-gov-rag/");
        next.Html.Should().Contain("password");
    }

    private async Task<Page> AskAsync(string user, string question, WebApplicationFactory<Program>? web = null)
    {
        var (browser, page) = await factory.LogInAsync(user, web);
        using (browser)
        {
            return await browser.SubmitAsync(page, "Input.Question", new() { ["Input.Question"] = question });
        }
    }

    private sealed class MovableClock : TimeProvider
    {
        private TimeSpan _moved;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _moved;

        public void Advance(TimeSpan time) => _moved += time;
    }
}
