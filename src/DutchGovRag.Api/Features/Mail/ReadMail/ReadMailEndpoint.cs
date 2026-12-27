using System.Security.Claims;
using DutchGovRag.Application.Features.Mail;
using DutchGovRag.ServiceDefaults.Security;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DutchGovRag.Api.Features.Mail.ReadMail;

/// <summary><c>POST /mail/proposals</c>: reads a mail and proposes what to record. Nothing is stored.</summary>
internal static class ReadMailEndpoint
{
    public static void MapReadMail(this IEndpointRouteBuilder routes) => routes.MapPost("/mail/proposals", HandleAsync);

    private static async Task<Results<Ok<ReadMailResponse>, ValidationProblem, StatusCodeHttpResult>> HandleAsync(
        ReadMailRequest request, ClaimsPrincipal user, ReadMailHandler handler, CancellationToken cancellationToken)
    {
        var errors = request.Validate();
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await handler.HandleAsync(request.ToMail(), user.ToReader().Id, cancellationToken) switch
        {
            ReadMailResult.WooRequest found => TypedResults.Ok(ReadMailResponse.From(found.Proposal, found.Model)),
            ReadMailResult.OtherMail other => TypedResults.Ok(ReadMailResponse.ForOtherMail(other.Model)),
            ReadMailResult.HiddenInstruction => TypedResults.Ok(ReadMailResponse.ForHiddenInstruction()),
            ReadMailResult.TooLong => TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["body"] = [$"The mail is too long. Use at most {ReadMailHandler.MaxMailBytes} bytes of UTF-8, with the sender and subject."],
            }),
            ReadMailResult.Busy => TypedResults.StatusCode(StatusCodes.Status429TooManyRequests),
            // The model behind the API failed, not the request.
            _ => TypedResults.StatusCode(StatusCodes.Status502BadGateway),
        };
    }
}
