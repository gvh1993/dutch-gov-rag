namespace DutchGovRag.Evals;

/// <summary>Calls the assistant through its public API, the same way as any other user.</summary>
internal sealed class AssistantClient(HttpClient httpClient)
{
    /// <summary>Imports the version of a law that is in force today.</summary>
    public async Task<ImportedLaw> ImportAsync(string lawId, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PutAsync($"/laws/{lawId}", content: null, cancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<ImportedLaw>(cancellationToken))!;
    }

    /// <summary>Imports an internal document with one section, or replaces it.</summary>
    public async Task ImportDocumentAsync(
        string id, string title, string readerGroup, string heading, string text, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PutAsJsonAsync($"/documents/{id}", new
        {
            title,
            source = $"https://intranet.example/{id}",
            readerGroups = new[] { readerGroup },
            sections = new[] { new { heading, text } },
        }, cancellationToken);
        response.EnsureSuccessStatusCode();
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

    private sealed record SearchResponse(IReadOnlyList<SearchResult> Results);

    private sealed record SearchResult(string Citation);
}

/// <param name="Title">The name of the law.</param>
/// <param name="ValidFrom">Start date of the version that was imported.</param>
/// <param name="Questions">Number of questions that a model wrote to find the articles by; 0 when that option is off.</param>
internal sealed record ImportedLaw(string Title, DateOnly ValidFrom, int Questions = 0);

/// <param name="Found">False when the assistant says that it does not know the answer.</param>
/// <param name="Answer">The text that the user sees.</param>
/// <param name="Sources">The articles that the answer refers to.</param>
/// <param name="Model">The language model that wrote the answer, or null when the assistant does not know the answer.</param>
internal sealed record AssistantAnswer(bool Found, string Answer, IReadOnlyList<AnswerSource> Sources, string? Model = null);

internal sealed record AnswerSource(string Citation);
