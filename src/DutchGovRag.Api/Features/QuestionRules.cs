using System.Diagnostics.CodeAnalysis;

namespace DutchGovRag.Api.Features;

/// <summary>What the API accepts as a question.</summary>
internal static class QuestionRules
{
    private const int MaxLength = 1000;

    public static readonly string Message = $"Ask a question of at most {MaxLength} characters.";

    public static bool IsValid([NotNullWhen(true)] string? question) =>
        !string.IsNullOrWhiteSpace(question) && question.Length <= MaxLength;
}
