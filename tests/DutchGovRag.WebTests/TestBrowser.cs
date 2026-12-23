using System.Net;
using System.Text.RegularExpressions;

namespace DutchGovRag.WebTests;

/// <summary>
/// Follows links between the application (in memory) and Keycloak (in a container), and keeps their cookies, like a
/// browser does. Not <see cref="CookieContainer"/>: that refuses secure cookies on http://localhost, which browsers allow.
/// </summary>
internal sealed partial class TestBrowser(Uri application, HttpMessageHandler applicationHandler) : IDisposable
{
    private readonly HttpMessageInvoker _application = new(applicationHandler);
    private readonly HttpMessageInvoker _network = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
    private readonly Dictionary<(string Site, string Name), string> _cookies = [];

    /// <summary>Where the browser is now, after following every redirect.</summary>
    private Uri? _address;

    /// <summary>The value of a cookie of the application. ASP.NET Core splits a large cookie in parts, such as "nameC1".</summary>
    public string Cookie(string name) => string.Concat(_cookies
        .Where(cookie => cookie.Key.Site == application.Authority && cookie.Key.Name.StartsWith(name, StringComparison.Ordinal))
        .OrderBy(cookie => cookie.Key.Name, StringComparer.Ordinal)
        .Select(cookie => cookie.Value));

    public void CopyCookiesFrom(TestBrowser other)
    {
        foreach (var (key, value) in other._cookies)
        {
            _cookies[key] = value;
        }
    }

    public Task<Page> OpenAsync(string address) => SendAsync(HttpMethod.Get, new Uri(_address ?? application, address), form: null);

    /// <summary>Submits the form on a page that contains <paramref name="field"/>, with its hidden fields.</summary>
    public Task<Page> SubmitAsync(Page page, string field, Dictionary<string, string> values)
    {
        var form = Form().Matches(page.Html).Select(match => match.Value).First(html => html.Contains(field, StringComparison.Ordinal));
        var fields = HiddenField().Matches(form).ToDictionary(
            match => WebUtility.HtmlDecode(match.Groups["name"].Value), match => WebUtility.HtmlDecode(match.Groups["value"].Value));
        foreach (var (name, value) in values)
        {
            fields[name] = value;
        }

        var action = Action().Match(form) is { Success: true } match ? WebUtility.HtmlDecode(match.Groups["url"].Value) : "";

        return SendAsync(HttpMethod.Post, new Uri(_address ?? application, action), fields);
    }

    public async Task<Page> SendAsync(HttpMethod method, Uri address, Dictionary<string, string>? form, string site = "same-origin")
    {
        for (var redirects = 0; redirects < 10; redirects++)
        {
            using var request = new HttpRequestMessage(method, address) { Content = form is null ? null : new FormUrlEncodedContent(form) };
            var host = address.Authority;
            request.Headers.TryAddWithoutValidation("Cookie", string.Join("; ", _cookies.Where(cookie => cookie.Key.Site == host).Select(cookie => $"{cookie.Key.Name}={cookie.Value}")));
            request.Headers.Add("Sec-Fetch-Site", site);

            using var response = await (host == application.Authority ? _application : _network).SendAsync(request, CancellationToken.None);
            foreach (var cookie in response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [])
            {
                Remember(host, cookie);
            }

            if (response.Headers.Location is { } location)
            {
                (method, address, form) = (HttpMethod.Get, new Uri(address, location), null);
                continue;
            }

            _address = address;
            var policy = response.Headers.TryGetValues("Content-Security-Policy", out var policies) ? policies.Single() : null;
            return new Page(response.StatusCode, address, await response.Content.ReadAsStringAsync(), policy);
        }

        throw new InvalidOperationException($"Too many redirects, the last one to {address}.");
    }

    public void Dispose()
    {
        _application.Dispose();
        _network.Dispose();
    }

    private void Remember(string site, string cookie)
    {
        var pair = cookie.Split(';')[0].Split('=', 2);
        var expired = cookie.Contains("Max-Age=0", StringComparison.OrdinalIgnoreCase) || cookie.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase);
        if (expired)
        {
            _cookies.Remove((site, pair[0]));
        }
        else
        {
            _cookies[(site, pair[0])] = pair[1];
        }
    }

    [GeneratedRegex("<form.*?</form>", RegexOptions.Singleline)]
    private static partial Regex Form();

    [GeneratedRegex("""<input type="hidden" name="(?<name>[^"]*)" value="(?<value>[^"]*)""")]
    private static partial Regex HiddenField();

    [GeneratedRegex("""action="(?<url>[^"]*)""")]
    private static partial Regex Action();
}

internal sealed record Page(HttpStatusCode Status, Uri Address, string Html, string? ContentSecurityPolicy);
