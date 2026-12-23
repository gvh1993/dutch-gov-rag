using System.Diagnostics.CodeAnalysis;
using DutchGovRag.Application.Features.Search;

namespace DutchGovRag.Api.Features;

/// <summary>What the API accepts as a question.</summary>
internal static class QuestionRules
{
    public static readonly string Message = $"Ask a question of at most {SearchLawsHandler.MaxQuestionLength} characters.";

    public static bool IsValid([NotNullWhen(true)] string? question) =>
        !string.IsNullOrWhiteSpace(question) && question.Length <= SearchLawsHandler.MaxQuestionLength;
}
