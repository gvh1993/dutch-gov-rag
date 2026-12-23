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

    /// <summary>Gets the closest chunks, the best match first. An article can occur more than once.</summary>
    public async Task<IReadOnlyList<SearchResult>> SearchAsync(string question, int limit, CancellationToken cancellationToken)
    {
        var response = await httpClient.GetFromJsonAsync<SearchResponse>(
            $"/search?question={Uri.EscapeDataString(question)}&limit={limit}", cancellationToken);

        return response!.Results;
    }

    /// <summary>Asks a question, the same way as a user does.</summary>
    public async Task<AssistantAnswer> AskAsync(string question, CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync("/answers", new { question }, cancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<AssistantAnswer>(cancellationToken))!;
    }

    private sealed record SearchResponse(IReadOnlyList<SearchResult> Results);
}

internal sealed record SearchResult(string Citation, string Text);

internal sealed record ImportedLaw(string Title, DateOnly ValidFrom);

/// <param name="Found">False when the assistant says that it does not know the answer.</param>
/// <param name="Answer">The text that the user sees.</param>
/// <param name="Sources">The articles that the answer refers to.</param>
/// <param name="Model">The language model that wrote the answer, or null when the assistant does not know the answer.</param>
internal sealed record AssistantAnswer(bool Found, string Answer, IReadOnlyList<AnswerSource> Sources, string? Model = null);

/// <param name="Number">The number that the answer uses for this source, which is its position in the search results.</param>
/// <param name="Citation">The name of the article.</param>
internal sealed record AnswerSource(int Number, string Citation);
