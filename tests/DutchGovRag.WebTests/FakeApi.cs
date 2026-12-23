using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace DutchGovRag.WebTests;

/// <summary>Takes the place of the API. Remembers the access tokens, and replies with what the question asks for.</summary>
internal sealed class FakeApi : HttpMessageHandler
{
    public const string Question = "Binnen hoeveel tijd beslist de overheid?";

    private const string Answer = """
        {
          "found": true,
          "answer": "Binnen vier weken [1]. <script>alert(1)</script>",
          "sources": [{ "number": 1, "citation": "Wet open overheid, Artikel 4.4", "link": "https://wetten.overheid.nl/woo#4.4" }],
          "model": "fake-model"
        }
        """;

    /// <summary>The token that came with each question.</summary>
    public ConcurrentDictionary<string, string?> Tokens { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadAsStringAsync(cancellationToken);
        Tokens[body] = request.Headers.Authorization?.Parameter;

        return Enum.GetValues<HttpStatusCode>().FirstOrDefault(status => body.Contains($"status {(int)status}", StringComparison.Ordinal)) switch
        {
            0 when body.Contains("onbereikbaar", StringComparison.Ordinal) => throw new HttpRequestException("No connection."),
            0 => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Answer, Encoding.UTF8, "application/json") },
            var status => new HttpResponseMessage(status),
        };
    }
}
