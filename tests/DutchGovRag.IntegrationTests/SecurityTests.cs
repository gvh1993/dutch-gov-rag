using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using DutchGovRag.Evals;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;

namespace DutchGovRag.IntegrationTests;

[ClassDataSource<RagApiFactory, KeycloakServer>(Shared = [SharedType.PerTestSession, SharedType.PerTestSession])]
public class SecurityTests(RagApiFactory factory, KeycloakServer keycloak)
{
    [Test]
    [Arguments("GET", "/search?question=ballon")]
    [Arguments("POST", "/answers")]
    [Arguments("POST", "/mail/proposals")]
    [Arguments("PUT", "/laws/BWBR0000020")]
    [Arguments("PUT", "/documents/handleiding")]
    [Arguments("POST", "/mcp")]
    [Arguments("GET", "/does-not-exist")]
    public async Task Request_GivenNoToken_ShouldBeUnauthorized(string method, string path)
    {
        (await SendAsync(method, path, token: null)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    [Arguments("/health/live")]
    [Arguments("/health/ready")]
    public async Task HealthProbe_GivenNoToken_ShouldBeAllowed(string path)
    {
        (await SendAsync("GET", path, token: null)).Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task Request_GivenTokenForAnotherApplication_ShouldBeUnauthorized() =>
        await ShouldBeUnauthorizedAsync(TestTokens.Create(audience: "another-api"));

    [Test]
    public async Task Request_GivenTokenOfAnotherIssuer_ShouldBeUnauthorized() =>
        await ShouldBeUnauthorizedAsync(TestTokens.Create(issuer: "https://login.test/realms/another"));

    [Test]
    public async Task Request_GivenTokenSignedWithAnotherKey_ShouldBeUnauthorized() =>
        await ShouldBeUnauthorizedAsync(TestTokens.Create(key: TestTokens.CreateKey()));

    [Test]
    public async Task Request_GivenExpiredToken_ShouldBeUnauthorized() =>
        // Longer ago than the five minutes that clocks may differ.
        await ShouldBeUnauthorizedAsync(TestTokens.Create(validFor: TimeSpan.FromMinutes(-10)));

    [Test]
    public async Task Import_GivenTokenWithoutRole_ShouldBeForbidden()
    {
        factory.Laws.Set("BWBR0000021", "Rolwet", "Een rol is rond.");
        var token = TestTokens.Create(roles: ["another-role"]);

        (await SendAsync("PUT", "/laws/BWBR0000021", token)).Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync("GET", "/search?question=rol", token)).Should().Be(HttpStatusCode.OK);
    }

    /// <summary>The settings of the login server and those of the API must match: address, audience, and the names of the role, user id and groups.</summary>
    [Test]
    public async Task Request_GivenTokensOfRealKeycloak_ShouldGetTheirRights()
    {
        await using var api = keycloak.Protect(factory);
        factory.Laws.Set("BWBR0000022", "Sleutelwet", "Een sleutel past.");
        using var tools = await LogInAsync("local-tools");
        using var legal = await LogInAsync("demo-legal");
        using var humanResources = await LogInAsync("demo-hr");

        using var law = await tools.PutAsync("/laws/BWBR0000022", content: null);
        using var document = await tools.PutAsJsonAsync("/documents/sleutelplan", new
        {
            title = "Sleutelplan",
            source = "https://intranet.example/sleutelplan",
            readerGroups = new[] { "/legal" },
            sections = new[] { new { heading = "1. Kluis", text = "Het sleutelplan van de kluis." } },
        });
        using var injectionTest = await LogInAsync(InjectionSet.Client);
        using var testDocument = await tools.PutAsJsonAsync($"/documents/{InjectionSet.DocumentId}", new
        {
            title = "Testdocument",
            source = "https://intranet.example/test",
            readerGroups = new[] { InjectionSet.ReaderGroup },
            sections = new[] { new { heading = "1. Kluis", text = "Het sleutelplan van de test." } },
        });
        using var forbidden = await legal.PutAsync("/laws/BWBR0000022", content: null);

        law.StatusCode.Should().Be(HttpStatusCode.OK);
        document.StatusCode.Should().Be(HttpStatusCode.OK);
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await legal.GetStringAsync("/search?question=sleutelplan&limit=20")).Should().Contain("Sleutelplan, 1. Kluis");
        (await legal.GetStringAsync("/search?question=sleutelplan&limit=20")).Should().NotContain("Testdocument");
        (await injectionTest.GetStringAsync("/search?question=sleutelplan&limit=20")).Should().Contain("Testdocument, 1. Kluis").And.NotContain("Sleutelplan, 1. Kluis");
        (await humanResources.GetStringAsync("/search?question=sleutelplan&limit=20")).Should().NotContain("Sleutelplan, 1. Kluis");

        async Task<HttpClient> LogInAsync(string client)
        {
            using var login = new AccessTokenHandler(keycloak.Authority, client, KeycloakServer.Secret, TimeProvider.System) { InnerHandler = new HttpClientHandler() };
            var token = await login.GetTokenAsync(CancellationToken.None);
            // The limits are per user, so every token needs the id of its user.
            new JsonWebToken(token).Subject.Should().NotBeNullOrEmpty();

            var httpClient = api.CreateClient();
            httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            return httpClient;
        }
    }

    private async Task ShouldBeUnauthorizedAsync(string token) =>
        (await SendAsync("GET", "/search?question=ballon", token)).Should().Be(HttpStatusCode.Unauthorized);

    private async Task<HttpStatusCode> SendAsync(string method, string path, string? token)
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await client.SendAsync(request);

        return response.StatusCode;
    }
}
