using DutchGovRag.Api.Security;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DutchGovRag.Api.Features.Laws.ImportLaw;

/// <summary><c>PUT /laws/{id}</c>: imports the version of a law that is in force today, or replaces it.</summary>
internal static class ImportLawEndpoint
{
    public static void MapImportLaw(this IEndpointRouteBuilder routes) => routes
        .MapPut("/laws/{id}", HandleAsync)
        .RequireAuthorization(policy => policy.RequireRole(Roles.LawImporter));

    private static async Task<Results<Ok<ImportLawResponse>, NotFound, ValidationProblem>> HandleAsync(
        string id, ImportLawHandler handler, CancellationToken cancellationToken)
    {
        if (!BwbId.IsValid(id))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["id"] = ["Use a BWB id, such as BWBR0005537."],
            });
        }

        return await handler.HandleAsync(new BwbId(id), cancellationToken) switch
        {
            ImportLawResult.Imported law => TypedResults.Ok(ImportLawResponse.From(law)),
            _ => TypedResults.NotFound(),
        };
    }
}
