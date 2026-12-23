using System.Net.Http.Headers;
using System.Text.Json.Serialization;

namespace DutchGovRag.Evals;

/// <summary>
/// Logs in as an application (the OAuth client credentials flow) and adds the access token to every request.
/// A token is valid for a few minutes and a run takes longer, so it is renewed when needed. The authority is the address of the OpenID Connect provider.
/// </summary>
public sealed class AccessTokenHandler(Uri authority, string clientId, string clientSecret, TimeProvider timeProvider) : DelegatingHandler
{
    /// <summary>Renew a little early, so a token does not expire on its way to the API.</summary>
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(30);

    private string? _token;
    private DateTimeOffset _renewAt;

    public async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        if (_token is not null && timeProvider.GetUtcNow() < _renewAt)
        {
            return _token;
        }

        var configuration = await SendAsync<ProviderConfiguration>(
            new HttpRequestMessage(HttpMethod.Get, $"{authority.AbsoluteUri.TrimEnd('/')}/.well-known/openid-configuration"), cancellationToken);
        var response = await SendAsync<TokenResponse>(
            new HttpRequestMessage(HttpMethod.Post, configuration.TokenEndpoint)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = clientId,
                    ["client_secret"] = clientSecret,
                }),
            },
            cancellationToken);

        _renewAt = timeProvider.GetUtcNow() + TimeSpan.FromSeconds(response.ExpiresIn) - Margin;
        return _token = response.AccessToken;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(cancellationToken));

        return await base.SendAsync(request, cancellationToken);
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using (request)
        {
            using var response = await base.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            return (await response.Content.ReadFromJsonAsync<T>(cancellationToken))!;
        }
    }

    private sealed record ProviderConfiguration([property: JsonPropertyName("token_endpoint")] Uri TokenEndpoint);

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
