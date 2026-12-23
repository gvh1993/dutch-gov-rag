using System.Net;
using AwesomeAssertions;
using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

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

    [Test]
    [Arguments("jurist", "/legal")]
    [Arguments("personeelsadviseur", "/human-resources")]
    public async Task Question_GivenUser_ShouldReachTheApiWithTheirOwnToken(string user, string group)
    {
        var question = $"{FakeApi.Question} Vraag van {user}";

        await AskAsync(user, question);

        var token = new JsonWebToken(factory.Api.Tokens.Single(request => request.Key.Contains(question, StringComparison.Ordinal)).Value);
        token.Audiences.Should().Contain("dutch-gov-rag-api");
        token.GetClaim("groups").Value.Should().Be(group);
        token.Subject.Should().NotBeNullOrEmpty();
    }

    /// <summary>
    /// The new tokens must also be in the cookie, or the next request would use the old refresh token. A response that
    /// is already being streamed cannot change a cookie anymore.
    /// </summary>
    [Test]
    public async Task Question_GivenTokenThatAlmostExpires_ShouldRenewAndKeepIt()
    {
        await using var web = WithTokensThatAlmostExpire();
        var (browser, page) = await factory.LogInAsync("jurist", web);
        using var _ = browser;
        var cookie = browser.Cookie("assistant");

        var answered = await browser.SubmitAsync(page, "Input.Question", new() { ["Input.Question"] = "Een vraag met een nieuw token" });

        answered.Html.Should().Contain("Binnen vier weken");
        browser.Cookie("assistant").Should().NotBe(cookie);
    }

    [Test]
    public async Task Question_GivenSessionThatEndedAtKeycloak_ShouldAskToLogInAgain()
    {
        await using var web = WithTokensThatAlmostExpire();
        var (browser, page) = await factory.LogInAsync("jurist", web);
        using var _ = browser;
        using var otherTab = factory.OpenBrowser(web);
        otherTab.CopyCookiesFrom(browser);
        await browser.SubmitAsync(page, "Uitloggen", []);

        var answered = await otherTab.SubmitAsync(page, "Input.Question", new() { ["Input.Question"] = "Een vraag na uitloggen" });

        answered.Html.Should().Contain("Je sessie is verlopen");
        factory.Api.Tokens.Keys.Should().NotContain(body => body.Contains("Een vraag na uitloggen"));
    }

    [Test]
    [Arguments("Input.Question")]
    [Arguments("Uitloggen")]
    public async Task Form_GivenNoLoginAnymore_ShouldExplainIt(string form)
    {
        var (browser, page) = await factory.LogInAsync("jurist");
        using var _ = browser;
        using var withoutCookies = factory.OpenBrowser();

        var after = await withoutCookies.SubmitAsync(page, form, []);

        after.Status.Should().Be(HttpStatusCode.OK);
        after.Address.AbsolutePath.Should().Be("/session-expired");
        after.Html.Should().Contain("Je sessie is verlopen").And.Contain("href=\"/login\"");
    }

    [Test]
    public async Task Answer_GivenReference_ShouldLinkToItsSource()
    {
        var page = await AskAsync("jurist", FakeApi.Question);

        page.Html.Should().Contain("Binnen vier weken [<a href=\"https://wetten.overheid.nl/woo#4.4\"");
        page.Html.Should().Contain("Wet open overheid, Artikel 4.4</a>").And.Contain("fake-model");
    }

    [Test]
    public async Task Answer_GivenHtml_ShouldShowItAsText()
    {
        var page = await AskAsync("jurist", FakeApi.Question);

        page.Html.Should().NotContain("<script>alert").And.Contain("&lt;script&gt;alert(1)");
    }

    [Test]
    [Arguments("status 401", "Je sessie is verlopen")]
    [Arguments("status 429", "Je vorige vraag wordt nog beantwoord")]
    [Arguments("status 500", "niet bereikbaar")]
    [Arguments("onbereikbaar", "niet bereikbaar")]
    public async Task Answer_GivenProblem_ShouldExplainIt(string question, string expected)
    {
        var page = await AskAsync("jurist", question);

        page.Status.Should().Be(HttpStatusCode.OK);
        page.Html.Should().Contain(expected);
    }

    [Test]
    [Arguments(0, "Vul een vraag in.")]
    [Arguments(1001, "Gebruik hoogstens 1000 tekens.")]
    public async Task Question_GivenInvalidLength_ShouldNotReachTheApi(int length, string expected)
    {
        var question = new string('q', length);

        var page = await AskAsync("jurist", question);

        page.Html.Should().Contain(expected);
        factory.Api.Tokens.Keys.Should().NotContain(body => body.Contains("\"\"") || body.Contains(new string('q', 1000)));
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
        factory.Api.Tokens.Keys.Should().NotContain(body => body.Contains(Question));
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

    /// <summary>Renews every token, because it does so ten minutes before the end and a token is valid for five.</summary>
    private WebApplicationFactory<Program> WithTokensThatAlmostExpire() =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<UserTokenManagementOptions>(options => options.RefreshBeforeExpiration = TimeSpan.FromMinutes(10))));

    private async Task<Page> AskAsync(string user, string question)
    {
        var (browser, page) = await factory.LogInAsync(user);
        using (browser)
        {
            return await browser.SubmitAsync(page, "Input.Question", new() { ["Input.Question"] = question });
        }
    }
}
