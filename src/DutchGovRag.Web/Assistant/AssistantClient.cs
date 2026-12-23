using System.Net;
using System.Net.Http.Headers;
using DutchGovRag.Web.Security;

namespace DutchGovRag.Web.Assistant;

/// <summary>Asks the API, in the name of the user: the API decides which documents this user may read.</summary>
internal sealed partial class AssistantClient(HttpClient httpClient, AccessToken accessToken, ILogger<AssistantClient> logger)
{
    public async Task<AssistantReply> AskAsync(string question, CancellationToken cancellationToken)
    {
        if (accessToken.Value is null)
        {
            return new AssistantReply(Answer: null, AssistantProblem.LoginExpired);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/answers") { Content = JsonContent.Create(new { question }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Value);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return new AssistantReply(await response.Content.ReadFromJsonAsync<AssistantAnswer>(cancellationToken));
            }

            LogRefused(response.StatusCode);
            return new AssistantReply(Answer: null, response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => AssistantProblem.LoginExpired,
                HttpStatusCode.TooManyRequests => AssistantProblem.TooManyRequests,
                _ => AssistantProblem.Unavailable,
            });
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogFailed(exception);
            return new AssistantReply(Answer: null, AssistantProblem.Unavailable);
        }
    }

    // Never log the question: it can contain personal data (ADR 8).
    [LoggerMessage(LogLevel.Warning, "The API refused a question with status {Status}.")]
    private partial void LogRefused(HttpStatusCode status);

    [LoggerMessage(LogLevel.Error, "The API did not answer a question.")]
    private partial void LogFailed(Exception exception);
}
