using System.Net;
using System.Web;
using AwesomeAssertions;
using DutchGovRag.IntegrationTests.Infrastructure;
using DutchGovRag.WebTests;
using Microsoft.IdentityModel.JsonWebTokens;
using ModelContextProtocol.Authentication;
using ModelContextProtocol.Client;

namespace DutchGovRag.IntegrationTests;

/// <summary>
/// The whole login of an AI application: the MCP client finds the login server, the user logs in there in a browser, and
/// the client gets a token. The settings of the realm, the API and the instructions in docs/use-it.md must match.
/// </summary>
[ClassDataSource<RagApiFactory, KeycloakServer>(Shared = [SharedType.PerTestSession, SharedType.PerTestSession])]
public class McpLoginTests(RagApiFactory factory, KeycloakServer keycloak)
{
    private static readonly Uri Endpoint = new("http://localhost:5080/mcp");

    [Test]
    [Arguments("http://localhost:33419/callback", "jurist")]
    [Arguments("http://127.0.0.1:33418/", "personeelsadviseur")]
    public async Task Connect_GivenUserWhoLogsIn_ShouldSearchAsThatUserAndNeverImport(string redirectUri, string user)
    {
        await using var api = keycloak.Protect(factory);
        using var importer = factory.CreateClient();
        using var import = await importer.PutAsJsonAsync($"/documents/loginplan-{user}", new
        {
            title = $"Loginplan van {user}",
            source = "https://intranet.example/loginplan",
            readerGroups = new[] { user == "jurist" ? "/legal" : "/human-resources" },
            sections = new[] { new { heading = "1. Inhoud", text = "Over het loginplan." } },
        });
        var network = new ToApiOrNetwork(api.Server.CreateHandler());
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = Endpoint,
                TransportMode = HttpTransportMode.StreamableHttp,
                OAuth = new ClientOAuthOptions
                {
                    ClientId = "ai-tools",
                    RedirectUri = new Uri(redirectUri),
                    AuthorizationCallbackHandler = (context, _) => LogInAsync(context, user),
                },
            },
            new HttpClient(network), ownsHttpClient: true));

        var result = await client.CallToolAsync("read_source", new Dictionary<string, object?> { ["citation"] = $"Loginplan van {user}, 1. Inhoud" });

        import.StatusCode.Should().Be(HttpStatusCode.OK);
        result.IsError.Should().NotBe(true, "the token has the group of the user");
        // The same client account cannot be used to change something, whoever logs in.
        new JsonWebToken(network.LastToken).Claims.Select(claim => claim.Type).Should().Contain("groups").And.NotContain("roles");
    }

    /// <summary>Opens the login page like a browser, and reads what the login server sends back to the AI application.</summary>
    private static async Task<AuthorizationResult?> LogInAsync(AuthorizationCallbackContext context, string user)
    {
        // The AI application listens on this address during the login.
        using var browser = new TestBrowser(new Uri(context.RedirectUri.GetLeftPart(UriPartial.Authority)), new EmptyPage());
        var login = await browser.OpenAsync(context.AuthorizationUri.AbsoluteUri);
        var consent = await browser.SubmitAsync(login, "password", new() { ["username"] = user, ["password"] = KeycloakServer.Secret });
        // Otherwise any program on the machine of the user gets a token unnoticed while the browser is logged in.
        consent.Html.Should().Contain("name=\"accept\"", "the user must agree the first time").And.Contain("interne documenten die jij mag lezen");
        var callback = await browser.SubmitAsync(consent, "accept", new() { ["accept"] = "Yes" });
        var parameters = HttpUtility.ParseQueryString(callback.Address.Query);

        return new AuthorizationResult { Code = parameters["code"], Iss = parameters["iss"], State = parameters["state"] };
    }

    /// <summary>Sends requests for the API to the one in memory, and those for the login server over the network.</summary>
    private sealed class ToApiOrNetwork(HttpMessageHandler api) : HttpMessageHandler
    {
        private readonly HttpMessageInvoker _api = new(api);
        private readonly HttpMessageInvoker _network = new(new SocketsHttpHandler());

        public string? LastToken { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Authority != Endpoint.Authority)
            {
                return _network.SendAsync(request, cancellationToken);
            }

            LastToken = request.Headers.Authorization?.Parameter ?? LastToken;
            return _api.SendAsync(request, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            _api.Dispose();
            _network.Dispose();
            base.Dispose(disposing);
        }
    }

    private sealed class EmptyPage : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
}
