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

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await handler.HandleAsync(request.ToDocument(new DocumentId(id)), cancellationToken) switch
        {
            ImportDocumentResult.Imported imported => TypedResults.Ok(new ImportDocumentResponse(imported.ChunkCount)),
            _ => TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["sections"] = [$"Use at most {DocumentChunker.MaxTextLength} characters per paragraph. A new line starts a new paragraph."],
            }),
        };
    }
}
