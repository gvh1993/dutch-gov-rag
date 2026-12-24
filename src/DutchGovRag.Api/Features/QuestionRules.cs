using DutchGovRag.Domain.Questions;

namespace DutchGovRag.Api.Features;

/// <summary>How the API explains the rules of <see cref="Question"/>, the same for endpoints and MCP tools.</summary>
internal static class QuestionRules
{
    public static readonly string Message = $"Ask a question of at most {Question.MaxLength} characters.";
}
