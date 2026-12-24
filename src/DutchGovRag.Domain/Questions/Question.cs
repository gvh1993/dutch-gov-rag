using System.Diagnostics.CodeAnalysis;

namespace DutchGovRag.Domain.Questions;

/// <summary>
/// A question that the assistant accepts. The handlers only take this type, so no host can forget to check the text.
/// </summary>
public sealed record Question
{
    /// <summary>In characters. Long enough for a question with its context, short enough to leave room for the sources.</summary>
    public const int MaxLength = 1000;

    public Question(string value)
    {
        if (!IsValid(value))
        {
            // Without the text itself: it can contain personal data, and exceptions end up in logs (ADR 8).
            throw new ArgumentException($"A question has 1 to {MaxLength} characters.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public static bool IsValid([NotNullWhen(true)] string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= MaxLength;

    /// <summary>Not the text, so it does not end up in a log by accident (ADR 8). Use <see cref="Value"/> for that.</summary>
    public override string ToString() => $"Question of {Value.Length} characters";
}
