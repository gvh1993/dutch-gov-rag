using DutchGovRag.Application.Features.Search;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DutchGovRag.Api.Features.Search.SearchLaws;

/// <summary><c>GET /search?question=...&amp;limit=5</c>: finds the parts of the law that are closest to a question.</summary>
internal static class SearchLawsEndpoint
{
    private const int MaxQuestionLength = 1000;
    private const int MaxLimit = 20;

    public static void MapSearchLaws(this IEndpointRouteBuilder routes) => routes.MapGet("/search", HandleAsync);

    private static async Task<Results<Ok<SearchLawsResponse>, ValidationProblem>> HandleAsync(
        SearchLawsHandler handler, CancellationToken cancellationToken, string question = "", int limit = 5)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(question) || question.Length > MaxQuestionLength)
        {
            errors["question"] = [$"Ask a question of at most {MaxQuestionLength} characters."];
        }

        if (limit is < 1 or > MaxLimit)
        {
            errors["limit"] = [$"Use a limit from 1 to {MaxLimit}."];
        }

        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok(SearchLawsResponse.From(await handler.HandleAsync(question, limit, cancellationToken)));
    }
}
