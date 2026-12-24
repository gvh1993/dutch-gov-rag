using System.Diagnostics.CodeAnalysis;

namespace DutchGovRag.Domain.Documents;

/// <summary>The title of a document or the heading of a section. Together they are the citation of an answer.</summary>
public sealed record DocumentName
{
    /// <summary>In characters. Long enough for a real title, and still readable in a citation.</summary>
    public const int MaxLength = 200;

    public DocumentName(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException($"A title or heading has 1 to {MaxLength} characters.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public static bool IsValid([NotNullWhen(true)] string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= MaxLength;

    public override string ToString() => Value;
}
