namespace DutchGovRag.Application.Features.Answers;

/// <summary>An answer in which every citation refers to a source.</summary>
/// <param name="Text">The answer, with references such as "[1]" to the number of a source.</param>
/// <param name="Sources">The sources that the text refers to, and no others.</param>
public sealed record Answer(string Text, IReadOnlyList<AnswerSource> Sources)
{
    /// <summary>Regular expression for "[1]" and "[1, 3]", with the numbers in the group <c>number</c>.</summary>
    public const string ReferencePattern = @"\[\s*(?<number>[0-9]+)(\s*,\s*(?<number>[0-9]+))*\s*\]";

    /// <summary>The language model that wrote the text, when the provider reports it.</summary>
    public string? Model { get; init; }
}
