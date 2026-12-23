using System.Security.Claims;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.ServiceDefaults.Security;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DutchGovRag.Api.Features.Search.SearchLaws;

/// <summary><c>GET /search?question=...&amp;limit=5</c>: finds the parts of the law that are closest to a question.</summary>
internal static class SearchLawsEndpoint
{
    private const int MaxLimit = 20;

    public static void MapSearchLaws(this IEndpointRouteBuilder routes) => routes.MapGet("/search", HandleAsync);

    private static async Task<Results<Ok<SearchLawsResponse>, ValidationProblem>> HandleAsync(
        ClaimsPrincipal user, SearchLawsHandler handler, CancellationToken cancellationToken, string question = "", int limit = 5)
    {
        var errors = new Dictionary<string, string[]>();
        if (!QuestionRules.IsValid(question))
        {
            errors["question"] = [QuestionRules.Message];
        }

        if (limit is < 1 or > MaxLimit)
        {
            errors["limit"] = [$"Use a limit from 1 to {MaxLimit}."];
        }

        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok(SearchLawsResponse.From(await handler.HandleAsync(question, user.ToReader(), limit, cancellationToken)));
    }
}
