using System.Security.Claims;
using DutchGovRag.Api.Security;
using DutchGovRag.Application.Features.Answers;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DutchGovRag.Api.Features.Answers.AnswerQuestion;

/// <summary><c>POST /answers</c>: answers a question from the imported laws, with citations.</summary>
internal static class AnswerQuestionEndpoint
{
    public static void MapAnswerQuestion(this IEndpointRouteBuilder routes) => routes
        .MapPost("/answers", HandleAsync)
        .RequireRateLimiting(RateLimitExtensions.LanguageModelPolicy);

    private static async Task<Results<Ok<AnswerQuestionResponse>, ValidationProblem>> HandleAsync(
        AnswerQuestionRequest request, ClaimsPrincipal user, AnswerQuestionHandler handler, CancellationToken cancellationToken)
    {
        if (!QuestionRules.IsValid(request.Question))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["question"] = [QuestionRules.Message] });
        }

        return TypedResults.Ok(AnswerQuestionResponse.From(await handler.HandleAsync(request.Question, user.ToReader(), cancellationToken)));
    }
}
