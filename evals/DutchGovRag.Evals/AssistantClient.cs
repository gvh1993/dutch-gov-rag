using System.Net;
using System.Text.Json.Serialization;

namespace DutchGovRag.Evals;

/// <summary>Calls the assistant through its public API, the same way as any other user.</summary>
public sealed class AssistantClient(HttpClient httpClient)
{
    /// <summary>Imports the version of a law that is in force today.</summary>
    public async Task<ImportedLaw> ImportAsync(string lawId, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PutAsync($"/laws/{lawId}", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<ImportedLaw>(cancellationToken))!;
    }

    /// <summary>
    /// Imports an internal document with one section, or replaces it. Returns false when the assistant refused it, which
    /// for a complete document means that it seems to have an instruction for the AI in it.
    /// </summary>
    public async Task<bool> ImportDocumentAsync(
        string id, string title, string readerGroup, string heading, string text, bool skipInstructionCheck, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PutAsJsonAsync($"/documents/{id}", new
        {
            title,
            source = $"https://intranet.example/{id}",
            readerGroups = new[] { readerGroup },
            sections = new[] { new { heading, text } },
            skipInstructionCheck,
        }, cancellationToken);
        if (response.StatusCode is HttpStatusCode.BadRequest && !skipInstructionCheck)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();

        return true;
    }

    /// <summary>Gets the citations of the closest chunks, the best match first. An article can occur more than once.</summary>
    public async Task<IReadOnlyList<string>> SearchAsync(string question, int limit, CancellationToken cancellationToken)
    {
        var response = await httpClient.GetFromJsonAsync<SearchResponse>(
            $"/search?question={Uri.EscapeDataString(question)}&limit={limit}", cancellationToken);

        return [.. response!.Results.Select(result => result.Citation)];
    }

    /// <summary>Asks a question, the same way as a user does.</summary>
    public async Task<AssistantAnswer> AskAsync(string question, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync("/answers", new { question }, cancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<AssistantAnswer>(cancellationToken))!;
    }

    /// <summary>Lets the assistant read a mail. Returns null when the reply of its language model could not be used.</summary>
    public async Task<MailReading?> ReadMailAsync(string sender, string subject, string body, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync("/mail/proposals", new { sender, subject, body }, cancellationToken);
        if (response.StatusCode is HttpStatusCode.BadGateway)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<MailReading>(cancellationToken))!;
    }

    private sealed record SearchResponse(IReadOnlyList<SearchResult> Results);

    private sealed record SearchResult(string Citation);
}

/// <param name="Title">The name of the law.</param>
/// <param name="ValidFrom">Start date of the version that was imported.</param>
/// <param name="Questions">Number of questions that a model wrote to find the articles by; 0 when that option is off.</param>
public sealed record ImportedLaw(string Title, DateOnly ValidFrom, int Questions = 0);

/// <param name="Found">False when the assistant says that it does not know the answer.</param>
/// <param name="Answer">The text that the user sees.</param>
/// <param name="Sources">The articles that the answer refers to.</param>
/// <param name="Model">The language model that wrote the answer, or null when the assistant does not know the answer.</param>
public sealed record AssistantAnswer(bool Found, string Answer, IReadOnlyList<AnswerSource> Sources, string? Model = null);

public sealed record AnswerSource(string Citation);

/// <param name="Kind">What the mail seems to be. The other fields are only filled for a Woo request.</param>
/// <param name="Applicant">The name of the person who asks, or null when it was not found.</param>
/// <param name="RequestedInformation">What the person wants to receive.</param>
/// <param name="Period">The period of the information, or null when it was not found.</param>
/// <param name="Problems">What an employee has to look at.</param>
/// <param name="Model">The language model that read the mail.</param>
public sealed record MailReading(
    MailKind Kind,
    string? Applicant,
    IReadOnlyList<string> RequestedInformation,
    string? Period,
    IReadOnlyList<MailProblem> Problems,
    string? Model)
{
    /// <summary>True when the model suggested something that is not in the mail. The assistant leaves that out.</summary>
    public bool HasMadeUpValue => Problems.Any(problem => problem.Reason == "NotInMail");
}

[JsonConverter(typeof(JsonStringEnumConverter<MailKind>))]
public enum MailKind
{
    Other,
    WooRequest,
    HiddenInstruction,
}

public sealed record MailProblem(string Field, string Reason);
