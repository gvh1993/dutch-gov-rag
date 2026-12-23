using System.Net;
using AwesomeAssertions;
using DutchGovRag.Evals;

namespace DutchGovRag.UnitTests.Evals;

public class AccessTokenHandlerTests
{
    private readonly FakeLoginServer _server = new();
    private readonly SettableClock _clock = new();

    [Test]
    public async Task Request_GivenValidToken_ShouldReuseIt()
    {
        using var client = CreateClient();

        await client.GetAsync("https://api.test/search");
        _clock.Now += TimeSpan.FromMinutes(4);
        await client.GetAsync("https://api.test/search");

        _server.TokensSeenByApi.Should().Equal("token-1", "token-1");
    }

    [Test]
    public async Task Request_GivenAlmostExpiredToken_ShouldRenewIt()
    {
        using var client = CreateClient();

        await client.GetAsync("https://api.test/search");
        _clock.Now += TimeSpan.FromSeconds(280);
        await client.GetAsync("https://api.test/search");

        _server.TokensSeenByApi.Should().Equal("token-1", "token-2");
    }

    private HttpClient CreateClient() =>
        new(new AccessTokenHandler(new Uri("https://login.test/realms/test"), "client", "secret", _clock) { InnerHandler = _server });

    private sealed class SettableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Gives a new token, valid for five minutes, on every login. Plays the API as well.</summary>
    private sealed class FakeLoginServer : HttpMessageHandler
    {
        private int _logins;

        public List<string?> TokensSeenByApi { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.RequestUri!.AbsoluteUri switch
            {
                "https://login.test/realms/test/.well-known/openid-configuration" => """{"token_endpoint":"https://login.test/token"}""",
                "https://login.test/token" => $$"""{"access_token":"token-{{++_logins}}","expires_in":300}""",
                _ => "",
            };
            if (request.RequestUri.Host == "api.test")
            {
                TokensSeenByApi.Add(request.Headers.Authorization?.Parameter);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}
