using System.Security.Claims;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Domain.Questions;
using DutchGovRag.ServiceDefaults.Security;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DutchGovRag.Api.Features.Answers.AnswerQuestion;

/// <summary><c>POST /answers</c>: answers a question from the imported laws, with citations.</summary>
internal static class AnswerQuestionEndpoint
{
    public static void MapAnswerQuestion(this IEndpointRouteBuilder routes) => routes.MapPost("/answers", HandleAsync);

    private static async Task<Results<Ok<AnswerQuestionResponse>, ValidationProblem, StatusCodeHttpResult>> HandleAsync(
        AnswerQuestionRequest request, ClaimsPrincipal user, AnswerQuestionHandler handler, CancellationToken cancellationToken)
    {
        if (!Question.IsValid(request.Question))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["question"] = [QuestionRules.Message] });
        }

        return await handler.HandleAsync(new Question(request.Question), user.ToReader(), cancellationToken) switch
        {
            AnswerResult.Found found => TypedResults.Ok(AnswerQuestionResponse.From(found.Answer)),
            AnswerResult.Busy => TypedResults.StatusCode(StatusCodes.Status429TooManyRequests),
            _ => TypedResults.Ok(AnswerQuestionResponse.NotFound),
        };
    }
}
