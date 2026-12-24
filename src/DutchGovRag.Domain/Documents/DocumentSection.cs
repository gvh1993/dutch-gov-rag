using System.Diagnostics.CodeAnalysis;

namespace DutchGovRag.Domain.Documents;

/// <summary>A part of a document with its own heading: the unit that answers refer to. It always has text.</summary>
public sealed class DocumentSection
{
    /// <param name="heading">For example "2. Termijnen".</param>
    /// <param name="text">One paragraph per line. Empty lines are left out.</param>
    public DocumentSection(DocumentName heading, string text)
    {
        if (!IsText(text))
        {
            throw new ArgumentException("A section needs a text.", nameof(text));
        }

        Heading = heading;
        Paragraphs = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    public DocumentName Heading { get; }

    /// <summary>The text in reading order.</summary>
    public IReadOnlyList<string> Paragraphs { get; }

    public static bool IsText([NotNullWhen(true)] string? value) => !string.IsNullOrWhiteSpace(value);
}
