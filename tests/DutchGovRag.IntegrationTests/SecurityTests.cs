using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using DotNet.Testcontainers.Builders;
using DutchGovRag.Evals;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.Keycloak;

namespace DutchGovRag.IntegrationTests;

[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class SecurityTests(RagApiFactory factory)
{
    [Test]
    [Arguments("GET", "/search?question=ballon")]
    [Arguments("POST", "/answers")]
    [Arguments("PUT", "/laws/BWBR0000020")]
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
        var token = TestTokens.Create(role: "another-role");

        (await SendAsync("PUT", "/laws/BWBR0000021", token)).Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync("GET", "/search?question=rol", token)).Should().Be(HttpStatusCode.OK);
    }

    /// <summary>The settings of the login server and those of the API must match: address, audience and name of the role.</summary>
    [Test]
    public async Task Import_GivenTokenOfRealKeycloak_ShouldBeAllowed()
    {
        const string Secret = "only-for-this-test";
        // Same image as the Aspire AppHost uses.
        await using var keycloak = new KeycloakBuilder("quay.io/keycloak/keycloak:26.8")
            .WithResourceMapping(FilePath.Of("dutch-gov-rag-realm.json"), DirectoryPath.Of("/opt/keycloak/data/import/"))
            .WithEnvironment("LOCAL_TOOLS_SECRET", Secret)
            .WithCommand("--import-realm")
            .Build();
        await keycloak.StartAsync();
        var authority = new Uri(new Uri(keycloak.GetBaseAddress()), "realms/dutch-gov-rag");
        await using var api = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Authority = authority.AbsoluteUri;
                options.RequireHttpsMetadata = false;
                // Undo the fake of the factory, so the API downloads the real one.
                options.Configuration = null;
            })));
        factory.Laws.Set("BWBR0000022", "Sleutelwet", "Een sleutel past.");
        using var login = new AccessTokenHandler(authority, "local-tools", Secret, TimeProvider.System) { InnerHandler = new HttpClientHandler() };
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await login.GetTokenAsync(CancellationToken.None));

        using var response = await client.PutAsync("/laws/BWBR0000022", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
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
