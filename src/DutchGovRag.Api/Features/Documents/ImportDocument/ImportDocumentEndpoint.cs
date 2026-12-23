using DutchGovRag.Api.Security;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Documents;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DutchGovRag.Api.Features.Documents.ImportDocument;

/// <summary><c>PUT /documents/{id}</c>: imports an internal document with the groups that may read it, or replaces it.</summary>
internal static class ImportDocumentEndpoint
{
    public static void MapImportDocument(this IEndpointRouteBuilder routes) => routes
        .MapPut("/documents/{id}", HandleAsync)
        .RequireAuthorization(policy => policy.RequireRole(Roles.DocumentImporter));

    private static async Task<Results<Ok<ImportDocumentResponse>, ValidationProblem>> HandleAsync(
        string id, ImportDocumentRequest request, ImportDocumentHandler handler, CancellationToken cancellationToken)
    {
        var errors = request.Validate();
        if (!DocumentId.IsValid(id))
        {
            errors["id"] = ["Use lowercase letters, digits and hyphens, such as werkinstructie-bezwaar."];
        }

        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok(new ImportDocumentResponse(await handler.HandleAsync(request.ToDocument(new DocumentId(id)), cancellationToken)));
    }
}
