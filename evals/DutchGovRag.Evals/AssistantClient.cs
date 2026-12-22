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

    /// <summary>Gets the citations of the closest chunks, the best match first. An article can occur more than once.</summary>
    public async Task<IReadOnlyList<string>> SearchAsync(string question, int limit, CancellationToken cancellationToken)
    {
        var response = await httpClient.GetFromJsonAsync<SearchResponse>(
            $"/search?question={Uri.EscapeDataString(question)}&limit={limit}", cancellationToken);

        return [.. response!.Results.Select(result => result.Citation)];
    }

    private sealed record SearchResponse(IReadOnlyList<SearchResult> Results);

    private sealed record SearchResult(string Citation);
}

internal sealed record ImportedLaw(string Title, DateOnly ValidFrom);
